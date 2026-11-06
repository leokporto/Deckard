-- 0003: access systems, access grants, offboardings and offboarding tasks (feature 004, research R1).
-- Additive, with one approved exception: the end-reason CHECKs of asset_assignment and license_grant
-- are dropped and re-created with the same name and the old list plus 'offboarding'. No existing row
-- can violate a list that only gained a value.

CREATE TABLE dbo.access_system (
    id           bigint IDENTITY(1,1) NOT NULL CONSTRAINT pk_access_system PRIMARY KEY,
    name         nvarchar(200) NOT NULL,
    name_key     AS UPPER(LTRIM(RTRIM(name))) PERSISTED,
    description  nvarchar(500) NULL,
    notes        nvarchar(max) NULL,
    is_active    bit           NOT NULL CONSTRAINT df_access_system_is_active DEFAULT 1,
    created_at   datetimeoffset(3) NOT NULL,
    updated_at   datetimeoffset(3) NOT NULL,
    CONSTRAINT ck_access_system_name CHECK (LEN(name) BETWEEN 1 AND 200),
    CONSTRAINT ux_access_system_name_key UNIQUE (name_key)
);

CREATE TABLE dbo.access_grant (
    id          bigint IDENTITY(1,1) NOT NULL CONSTRAINT pk_access_grant PRIMARY KEY,
    system_id   bigint        NOT NULL CONSTRAINT fk_access_grant_system REFERENCES dbo.access_system (id),
    person_id   bigint        NOT NULL CONSTRAINT fk_access_grant_person REFERENCES dbo.person (id),
    account     nvarchar(200) NOT NULL,
    start_date  date          NOT NULL,
    end_date    date          NULL,
    end_reason  nvarchar(30)  NULL CONSTRAINT ck_access_grant_end_reason CHECK (end_reason IN
                    ('revocation', 'offboarding', 'correction')),
    note        nvarchar(max) NULL,
    created_by  nvarchar(320) NOT NULL,
    created_at  datetimeoffset(3) NOT NULL,
    closed_by   nvarchar(320) NULL,
    closed_at   datetimeoffset(3) NULL,
    CONSTRAINT ck_access_grant_account CHECK (LEN(account) BETWEEN 1 AND 200),
    CONSTRAINT ck_access_grant_end CHECK (
        (end_date IS NULL AND end_reason IS NULL AND closed_by IS NULL AND closed_at IS NULL)
        OR (end_date IS NOT NULL AND end_reason IS NOT NULL AND closed_by IS NOT NULL AND closed_at IS NOT NULL)),
    CONSTRAINT ck_access_grant_dates CHECK (end_date IS NULL OR end_date >= start_date),
    CONSTRAINT ck_access_grant_correction_note CHECK (end_reason <> 'correction' OR note IS NOT NULL)
);

CREATE UNIQUE INDEX ux_access_grant_open ON dbo.access_grant (system_id, person_id) WHERE end_date IS NULL;
CREATE INDEX ix_access_grant_person ON dbo.access_grant (person_id);

CREATE TABLE dbo.offboarding (
    id                      bigint IDENTITY(1,1) NOT NULL CONSTRAINT pk_offboarding PRIMARY KEY,
    person_id               bigint        NOT NULL CONSTRAINT fk_offboarding_person REFERENCES dbo.person (id),
    status                  nvarchar(30)  NOT NULL CONSTRAINT ck_offboarding_status CHECK (status IN
                                ('open', 'completed', 'cancelled')),
    effective_date          date          NULL,
    opened_by               nvarchar(320) NOT NULL,
    opened_at               datetimeoffset(3) NOT NULL,
    checklist_generated_at  datetimeoffset(3) NOT NULL,
    closed_by               nvarchar(320) NULL,
    closed_at               datetimeoffset(3) NULL,
    reinstated_by           nvarchar(320) NULL,
    reinstated_at           datetimeoffset(3) NULL,
    CONSTRAINT ck_offboarding_effective_date CHECK (
        (status = 'completed' AND effective_date IS NOT NULL) OR (status <> 'completed' AND effective_date IS NULL)),
    CONSTRAINT ck_offboarding_closed CHECK (
        (status = 'open' AND closed_by IS NULL AND closed_at IS NULL)
        OR (status <> 'open' AND closed_by IS NOT NULL AND closed_at IS NOT NULL)),
    CONSTRAINT ck_offboarding_reinstated CHECK (
        (reinstated_by IS NULL AND reinstated_at IS NULL)
        OR (status = 'completed' AND reinstated_by IS NOT NULL AND reinstated_at IS NOT NULL))
);

CREATE UNIQUE INDEX ux_offboarding_open ON dbo.offboarding (person_id) WHERE status = 'open';
CREATE UNIQUE INDEX ux_offboarding_offboarded ON dbo.offboarding (person_id)
    WHERE status = 'completed' AND reinstated_at IS NULL;

CREATE TABLE dbo.offboarding_task (
    id                   bigint IDENTITY(1,1) NOT NULL CONSTRAINT pk_offboarding_task PRIMARY KEY,
    offboarding_id       bigint        NOT NULL CONSTRAINT fk_offboarding_task_offboarding REFERENCES dbo.offboarding (id),
    kind                 nvarchar(30)  NOT NULL CONSTRAINT ck_offboarding_task_kind CHECK (kind IN
                             ('collect_asset', 'remove_license', 'reduce_seat', 'revoke_access', 'transfer_holder')),
    asset_assignment_id  bigint        NULL CONSTRAINT fk_offboarding_task_asset_assignment REFERENCES dbo.asset_assignment (id),
    license_grant_id     bigint        NULL CONSTRAINT fk_offboarding_task_license_grant REFERENCES dbo.license_grant (id),
    access_grant_id      bigint        NULL CONSTRAINT fk_offboarding_task_access_grant REFERENCES dbo.access_grant (id),
    license_id           bigint        NULL CONSTRAINT fk_offboarding_task_license REFERENCES dbo.license (id),
    due_date             date          NULL,
    status               nvarchar(30)  NOT NULL CONSTRAINT ck_offboarding_task_status CHECK (status IN
                             ('pending', 'done', 'not_applicable')),
    justification        nvarchar(1000) NULL,
    resolved_by          nvarchar(320) NULL,
    resolved_at          datetimeoffset(3) NULL,
    created_at           datetimeoffset(3) NOT NULL,
    CONSTRAINT ck_offboarding_task_one_ref CHECK (
        (CASE WHEN asset_assignment_id IS NOT NULL THEN 1 ELSE 0 END)
        + (CASE WHEN license_grant_id IS NOT NULL THEN 1 ELSE 0 END)
        + (CASE WHEN access_grant_id IS NOT NULL THEN 1 ELSE 0 END)
        + (CASE WHEN license_id IS NOT NULL THEN 1 ELSE 0 END) = 1),
    CONSTRAINT ck_offboarding_task_kind_ref CHECK (
        (kind = 'collect_asset' AND asset_assignment_id IS NOT NULL)
        OR (kind IN ('remove_license', 'reduce_seat') AND license_grant_id IS NOT NULL)
        OR (kind = 'revoke_access' AND access_grant_id IS NOT NULL)
        OR (kind = 'transfer_holder' AND license_id IS NOT NULL)),
    CONSTRAINT ck_offboarding_task_due_date CHECK (kind = 'reduce_seat' OR due_date IS NULL),
    CONSTRAINT ck_offboarding_task_justification CHECK (
        status <> 'not_applicable' OR LEN(LTRIM(RTRIM(ISNULL(justification, '')))) > 0),
    CONSTRAINT ck_offboarding_task_resolved CHECK (
        (status = 'pending' AND resolved_by IS NULL AND resolved_at IS NULL)
        OR (status <> 'pending' AND resolved_by IS NOT NULL AND resolved_at IS NOT NULL))
);

CREATE UNIQUE INDEX ux_offboarding_task_asset_assignment ON dbo.offboarding_task (offboarding_id, kind, asset_assignment_id)
    WHERE asset_assignment_id IS NOT NULL;
CREATE UNIQUE INDEX ux_offboarding_task_license_grant ON dbo.offboarding_task (offboarding_id, kind, license_grant_id)
    WHERE license_grant_id IS NOT NULL;
CREATE UNIQUE INDEX ux_offboarding_task_access_grant ON dbo.offboarding_task (offboarding_id, kind, access_grant_id)
    WHERE access_grant_id IS NOT NULL;
CREATE UNIQUE INDEX ux_offboarding_task_license ON dbo.offboarding_task (offboarding_id, kind, license_id)
    WHERE license_id IS NOT NULL;

ALTER TABLE dbo.asset_assignment DROP CONSTRAINT ck_asset_assignment_end_reason;
ALTER TABLE dbo.asset_assignment ADD CONSTRAINT ck_asset_assignment_end_reason CHECK (end_reason IN
    ('return', 'transfer', 'retirement', 'loss', 'correction', 'retroactive', 'offboarding'));

ALTER TABLE dbo.license_grant DROP CONSTRAINT ck_license_grant_end_reason;
ALTER TABLE dbo.license_grant ADD CONSTRAINT ck_license_grant_end_reason CHECK (end_reason IN
    ('removal', 'asset_retired', 'asset_lost', 'license_deactivated', 'sync', 'correction', 'offboarding'));
