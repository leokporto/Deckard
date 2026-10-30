-- 0002: licenses, packages, license grants, usage view and sync counts (feature 003, research R1).
-- Additive only: new tables, indexes, a view and defaulted columns on sync_run. Nothing existing is
-- renamed, removed or altered.

CREATE TABLE dbo.license (
    id                 bigint IDENTITY(1,1) NOT NULL CONSTRAINT pk_license PRIMARY KEY,
    kind               nvarchar(30)  NOT NULL CONSTRAINT ck_license_kind CHECK (kind IN ('license', 'package')),
    parent_id          bigint        NULL CONSTRAINT fk_license_parent REFERENCES dbo.license (id),
    name               nvarchar(200) NOT NULL,
    vendor             nvarchar(200) NULL,
    metric             nvarchar(30)  NULL CONSTRAINT ck_license_metric CHECK (metric IN
                           ('per_person', 'per_device', 'per_core', 'shared')),
    quantity           int           NULL,
    origin             nvarchar(30)  NULL CONSTRAINT ck_license_origin CHECK (origin IN
                           ('oem', 'retail', 'volume', 'subscription', 'partner_benefit', 'vs_subscription')),
    billing            nvarchar(30)  NULL CONSTRAINT ck_license_billing CHECK (billing IN
                           ('included_in_package', 'fixed_cost', 'per_seat')),
    start_date         date          NULL,
    end_date           date          NULL,
    next_billing_date  date          NULL,
    cost               decimal(12,2) NULL,
    cost_period        nvarchar(30)  NULL CONSTRAINT ck_license_cost_period CHECK (cost_period IN ('monthly', 'yearly', 'one_time')),
    contract           nvarchar(200) NULL,
    portal_url         nvarchar(500) NULL,
    holder_person_id   bigint        NULL CONSTRAINT fk_license_holder REFERENCES dbo.person (id),
    dev_test_only      bit           NOT NULL CONSTRAINT df_license_dev_test_only DEFAULT 0,
    is_active          bit           NOT NULL CONSTRAINT df_license_is_active DEFAULT 1,
    source             nvarchar(30)  NOT NULL CONSTRAINT df_license_source DEFAULT 'manual'
                           CONSTRAINT ck_license_source CHECK (source IN ('manual', 'entra')),
    sku_part_number    nvarchar(100) NULL,
    sku_id             uniqueidentifier NULL,
    notes              nvarchar(max) NULL,
    created_at         datetimeoffset(3) NOT NULL,
    updated_at         datetimeoffset(3) NOT NULL,
    CONSTRAINT ck_license_name CHECK (LEN(name) BETWEEN 1 AND 200),
    CONSTRAINT ck_license_kind_fields CHECK (
        (kind = 'package' AND parent_id IS NULL AND metric IS NULL AND quantity IS NULL)
        OR (kind = 'license' AND metric IS NOT NULL)),
    CONSTRAINT ck_license_parent_not_self CHECK (parent_id <> id),
    CONSTRAINT ck_license_included_needs_parent CHECK (billing <> 'included_in_package' OR parent_id IS NOT NULL),
    CONSTRAINT ck_license_oem_metric CHECK (origin <> 'oem' OR metric IN ('per_device', 'per_core')),
    CONSTRAINT ck_license_quantity CHECK (quantity IS NULL OR quantity >= 0),
    CONSTRAINT ck_license_dates CHECK (end_date IS NULL OR start_date IS NULL OR end_date >= start_date),
    CONSTRAINT ck_license_cost CHECK (cost IS NULL OR (cost >= 0 AND cost_period IS NOT NULL)),
    CONSTRAINT ck_license_source_entra CHECK (source <> 'entra' OR (sku_part_number IS NOT NULL AND sku_id IS NOT NULL)),
    CONSTRAINT ck_license_source_manual CHECK (source <> 'manual' OR (sku_part_number IS NULL AND sku_id IS NULL))
);

CREATE UNIQUE INDEX ux_license_sku_part_number ON dbo.license (sku_part_number) WHERE sku_part_number IS NOT NULL;
CREATE INDEX ix_license_parent ON dbo.license (parent_id);
CREATE INDEX ix_license_holder ON dbo.license (holder_person_id);

CREATE TABLE dbo.license_grant (
    id          bigint IDENTITY(1,1) NOT NULL CONSTRAINT pk_license_grant PRIMARY KEY,
    license_id  bigint        NOT NULL CONSTRAINT fk_license_grant_license REFERENCES dbo.license (id),
    person_id   bigint        NULL CONSTRAINT fk_license_grant_person REFERENCES dbo.person (id),
    asset_id    bigint        NULL CONSTRAINT fk_license_grant_asset REFERENCES dbo.asset (id),
    units       int           NULL,
    source      nvarchar(30)  NOT NULL CONSTRAINT ck_license_grant_source CHECK (source IN ('manual', 'entra')),
    start_date  date          NOT NULL,
    end_date    date          NULL,
    end_reason  nvarchar(30)  NULL CONSTRAINT ck_license_grant_end_reason CHECK (end_reason IN
                    ('removal', 'asset_retired', 'asset_lost', 'license_deactivated', 'sync', 'correction')),
    note        nvarchar(max) NULL,
    created_by  nvarchar(320) NOT NULL,
    created_at  datetimeoffset(3) NOT NULL,
    closed_by   nvarchar(320) NULL,
    closed_at   datetimeoffset(3) NULL,
    CONSTRAINT ck_license_grant_one_target CHECK (
        (CASE WHEN person_id IS NOT NULL THEN 1 ELSE 0 END) + (CASE WHEN asset_id IS NOT NULL THEN 1 ELSE 0 END) = 1),
    CONSTRAINT ck_license_grant_end CHECK (
        (end_date IS NULL AND end_reason IS NULL AND closed_by IS NULL AND closed_at IS NULL)
        OR (end_date IS NOT NULL AND end_reason IS NOT NULL AND closed_by IS NOT NULL AND closed_at IS NOT NULL)),
    CONSTRAINT ck_license_grant_dates CHECK (end_date IS NULL OR end_date >= start_date),
    CONSTRAINT ck_license_grant_units CHECK (units IS NULL OR units > 0),
    CONSTRAINT ck_license_grant_correction_note CHECK (end_reason IS NULL OR end_reason <> 'correction' OR LEN(LTRIM(note)) > 0)
);

-- One open grant per license and target.
CREATE UNIQUE INDEX ux_license_grant_open_person ON dbo.license_grant (license_id, person_id) WHERE end_date IS NULL AND person_id IS NOT NULL;
CREATE UNIQUE INDEX ux_license_grant_open_asset ON dbo.license_grant (license_id, asset_id) WHERE end_date IS NULL AND asset_id IS NOT NULL;
CREATE INDEX ix_license_grant_person ON dbo.license_grant (person_id);
CREATE INDEX ix_license_grant_asset ON dbo.license_grant (asset_id);
CREATE INDEX ix_license_grant_license_start ON dbo.license_grant (license_id, start_date);

ALTER TABLE dbo.sync_run ADD
    licenses_created     int NOT NULL CONSTRAINT df_sync_run_licenses_created     DEFAULT 0,
    licenses_updated     int NOT NULL CONSTRAINT df_sync_run_licenses_updated     DEFAULT 0,
    licenses_deactivated int NOT NULL CONSTRAINT df_sync_run_licenses_deactivated DEFAULT 0,
    grants_opened        int NOT NULL CONSTRAINT df_sync_run_grants_opened        DEFAULT 0,
    grants_closed        int NOT NULL CONSTRAINT df_sync_run_grants_closed        DEFAULT 0;

-- Consumption and availability are always computed, never stored (research R3). CREATE VIEW must be
-- alone in its batch, hence EXEC. SQL Server 2017: no GREATEST/LEAST.
EXEC (N'
CREATE VIEW dbo.v_license_usage AS
SELECT
    l.id AS license_id,
    c.consumed,
    a.available,
    COALESCE(l.end_date, p.end_date) AS effective_end_date,
    CAST(CASE WHEN l.end_date IS NULL AND p.end_date IS NOT NULL THEN 1 ELSE 0 END AS bit) AS end_date_inherited,
    CAST(CASE WHEN a.available < 0 THEN 1 ELSE 0 END AS bit) AS over_allocated,
    CASE WHEN l.billing = ''per_seat'' AND a.available > 0 THEN a.available ELSE 0 END AS unassigned_paid_seats
FROM dbo.license l
LEFT JOIN dbo.license p ON p.id = l.parent_id
CROSS APPLY (
    SELECT COUNT(*) AS open_count, SUM(g.units) AS open_units
    FROM dbo.license_grant g
    WHERE g.license_id = l.id AND g.end_date IS NULL
) og
CROSS APPLY (
    SELECT CASE
        WHEN l.kind = ''package'' THEN NULL
        WHEN l.metric = ''per_core'' THEN COALESCE(og.open_units, 0)
        ELSE og.open_count
    END AS consumed
) c
CROSS APPLY (
    SELECT CASE
        WHEN l.kind = ''license'' AND l.metric IN (''per_person'', ''per_device'', ''per_core'') AND l.quantity IS NOT NULL
            THEN l.quantity - c.consumed
    END AS available
) a;
');
