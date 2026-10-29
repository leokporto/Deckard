-- 0001: people, assets, asset assignments, asset status changes and Entra sync runs.
-- Enum-like columns are nvarchar(30) constrained to snake_case values (research R3).
-- Normalized uniqueness uses persisted computed columns, so it does not depend on the collation.

CREATE TABLE dbo.person (
    id               bigint IDENTITY(1,1) NOT NULL CONSTRAINT pk_person PRIMARY KEY,
    source           nvarchar(30)     NOT NULL CONSTRAINT ck_person_source CHECK (source IN ('entra', 'manual')),
    entra_object_id  uniqueidentifier NULL,
    display_name     nvarchar(200)    NOT NULL,
    email            nvarchar(320)    NULL,
    email_key        AS LOWER(LTRIM(RTRIM(email))) PERSISTED,
    job_title        nvarchar(200)    NULL,
    department       nvarchar(200)    NULL,
    phone            nvarchar(50)     NULL,
    account_enabled  bit              NULL,
    is_active        bit              NOT NULL CONSTRAINT df_person_is_active DEFAULT 1,
    notes            nvarchar(max)    NULL,
    created_at       datetimeoffset(3) NOT NULL,
    updated_at       datetimeoffset(3) NOT NULL,
    CONSTRAINT ck_person_source_entra  CHECK (source <> 'entra'  OR (entra_object_id IS NOT NULL AND account_enabled IS NOT NULL)),
    CONSTRAINT ck_person_source_manual CHECK (source <> 'manual' OR (entra_object_id IS NULL AND account_enabled IS NULL)),
    CONSTRAINT ck_person_display_name  CHECK (LEN(display_name) BETWEEN 1 AND 200)
);

CREATE UNIQUE INDEX ux_person_entra_object_id ON dbo.person (entra_object_id) WHERE entra_object_id IS NOT NULL;
CREATE UNIQUE INDEX ux_person_email ON dbo.person (email_key) WHERE email IS NOT NULL;

CREATE TABLE dbo.asset (
    id                 bigint IDENTITY(1,1) NOT NULL CONSTRAINT pk_asset PRIMARY KEY,
    asset_tag          nvarchar(50)  NOT NULL,
    asset_tag_key      AS UPPER(LTRIM(RTRIM(asset_tag))) PERSISTED,
    type               nvarchar(30)  NOT NULL CONSTRAINT ck_asset_type CHECK (type IN
                           ('notebook', 'desktop', 'physical_server', 'virtual_server', 'network_device', 'monitor', 'phone', 'other')),
    status             nvarchar(30)  NOT NULL CONSTRAINT ck_asset_status CHECK (status IN
                           ('in_stock', 'in_use', 'in_repair', 'retired', 'lost')),
    serial_number      nvarchar(100) NULL,
    serial_number_key  AS UPPER(LTRIM(RTRIM(serial_number))) PERSISTED,
    manufacturer       nvarchar(100) NULL,
    model              nvarchar(100) NULL,
    purchase_date      date          NULL,
    warranty_end       date          NULL,
    environment        nvarchar(30)  NULL CONSTRAINT ck_asset_environment CHECK (environment IN ('production', 'test', 'development')),
    cpu_cores          int           NULL,
    host_asset_id      bigint        NULL CONSTRAINT fk_asset_host REFERENCES dbo.asset (id),
    notes              nvarchar(max) NULL,
    created_at         datetimeoffset(3) NOT NULL,
    updated_at         datetimeoffset(3) NOT NULL,
    CONSTRAINT ck_asset_asset_tag      CHECK (LEN(asset_tag) BETWEEN 1 AND 50),
    CONSTRAINT ck_asset_server_fields  CHECK (type IN ('physical_server', 'virtual_server') OR (environment IS NULL AND cpu_cores IS NULL)),
    CONSTRAINT ck_asset_host_only_vm   CHECK (host_asset_id IS NULL OR type = 'virtual_server'),
    CONSTRAINT ck_asset_host_not_self  CHECK (host_asset_id <> id),
    CONSTRAINT ck_asset_warranty       CHECK (warranty_end IS NULL OR purchase_date IS NULL OR warranty_end >= purchase_date),
    CONSTRAINT ck_asset_cpu_cores      CHECK (cpu_cores IS NULL OR cpu_cores > 0)
);

CREATE UNIQUE INDEX ux_asset_tag ON dbo.asset (asset_tag_key);
CREATE UNIQUE INDEX ux_asset_serial_number ON dbo.asset (serial_number_key) WHERE serial_number IS NOT NULL;

CREATE TABLE dbo.asset_assignment (
    id          bigint IDENTITY(1,1) NOT NULL CONSTRAINT pk_asset_assignment PRIMARY KEY,
    asset_id    bigint        NOT NULL CONSTRAINT fk_asset_assignment_asset  REFERENCES dbo.asset (id),
    person_id   bigint        NOT NULL CONSTRAINT fk_asset_assignment_person REFERENCES dbo.person (id),
    start_date  date          NOT NULL,
    end_date    date          NULL,
    end_reason  nvarchar(30)  NULL CONSTRAINT ck_asset_assignment_end_reason CHECK (end_reason IN
                    ('return', 'transfer', 'retirement', 'loss', 'correction', 'retroactive')),
    note        nvarchar(max) NULL,
    created_by  nvarchar(320) NOT NULL,
    created_at  datetimeoffset(3) NOT NULL,
    closed_by   nvarchar(320) NULL,
    closed_at   datetimeoffset(3) NULL,
    CONSTRAINT ck_asset_assignment_end CHECK (
        (end_date IS NULL AND end_reason IS NULL AND closed_by IS NULL AND closed_at IS NULL)
        OR (end_date IS NOT NULL AND end_reason IS NOT NULL AND closed_by IS NOT NULL AND closed_at IS NOT NULL)),
    CONSTRAINT ck_asset_assignment_dates CHECK (end_date IS NULL OR end_date >= start_date),
    CONSTRAINT ck_asset_assignment_correction_note CHECK (end_reason IS NULL OR end_reason <> 'correction' OR LEN(LTRIM(note)) > 0)
);

-- One open assignment per asset.
CREATE UNIQUE INDEX ux_asset_assignment_open ON dbo.asset_assignment (asset_id) WHERE end_date IS NULL;
CREATE INDEX ix_asset_assignment_asset_start ON dbo.asset_assignment (asset_id, start_date);
CREATE INDEX ix_asset_assignment_person ON dbo.asset_assignment (person_id);

CREATE TABLE dbo.asset_status_change (
    id              bigint IDENTITY(1,1) NOT NULL CONSTRAINT pk_asset_status_change PRIMARY KEY,
    asset_id        bigint        NOT NULL CONSTRAINT fk_asset_status_change_asset REFERENCES dbo.asset (id),
    from_status     nvarchar(30)  NULL CONSTRAINT ck_asset_status_change_from_status CHECK (from_status IN
                        ('in_stock', 'in_use', 'in_repair', 'retired', 'lost')),
    to_status       nvarchar(30)  NOT NULL CONSTRAINT ck_asset_status_change_to_status CHECK (to_status IN
                        ('in_stock', 'in_use', 'in_repair', 'retired', 'lost')),
    effective_date  date          NOT NULL,
    note            nvarchar(max) NULL,
    created_by      nvarchar(320) NOT NULL,
    created_at      datetimeoffset(3) NOT NULL,
    CONSTRAINT ck_asset_status_change_differs CHECK (from_status IS NULL OR from_status <> to_status)
);

CREATE INDEX ix_asset_status_change_asset ON dbo.asset_status_change (asset_id, effective_date, created_at);

CREATE TABLE dbo.sync_run (
    id              bigint IDENTITY(1,1) NOT NULL CONSTRAINT pk_sync_run PRIMARY KEY,
    started_at      datetimeoffset(3) NOT NULL,
    finished_at     datetimeoffset(3) NOT NULL,
    triggered_by    nvarchar(320) NOT NULL,
    status          nvarchar(30)  NOT NULL CONSTRAINT ck_sync_run_status CHECK (status IN ('succeeded', 'failed')),
    created_count   int NOT NULL CONSTRAINT df_sync_run_created_count  DEFAULT 0,
    updated_count   int NOT NULL CONSTRAINT df_sync_run_updated_count  DEFAULT 0,
    disabled_count  int NOT NULL CONSTRAINT df_sync_run_disabled_count DEFAULT 0,
    error_message   nvarchar(max) NULL
);
