-- 0004: risk alerts and per-user read marks (feature 005, research R4, R8, R10).
-- Purely additive: two new tables with their indexes and CHECKs. No existing structure changes.
-- RULE is a reserved T-SQL keyword, so the column is always written [rule].

CREATE TABLE dbo.alert (
    id            bigint IDENTITY(1,1) NOT NULL CONSTRAINT pk_alert PRIMARY KEY,
    [rule]        nvarchar(50)      NOT NULL CONSTRAINT ck_alert_rule CHECK ([rule] IN
                      ('license_end', 'license_billing', 'seats_unassigned', 'over_allocated', 'holder_inactive',
                       'dev_test_in_production', 'disabled_account_with_items', 'offboarded_with_items', 'sync_failed')),
    severity      nvarchar(20)      NOT NULL CONSTRAINT ck_alert_severity CHECK (severity IN ('info', 'warning', 'critical')),
    dedup_key     nvarchar(200)     NOT NULL,
    band          int               NULL CONSTRAINT ck_alert_band CHECK (band IN (60, 30, 7)),
    target_date   date              NULL,
    license_id    bigint            NULL CONSTRAINT fk_alert_license REFERENCES dbo.license (id),
    person_id     bigint            NULL CONSTRAINT fk_alert_person REFERENCES dbo.person (id),
    asset_id      bigint            NULL CONSTRAINT fk_alert_asset REFERENCES dbo.asset (id),
    payload       nvarchar(max)     NOT NULL CONSTRAINT ck_alert_payload CHECK (ISJSON(payload) = 1),
    opened_at     datetimeoffset(3) NOT NULL,
    last_seen_at  datetimeoffset(3) NOT NULL,
    closed_at     datetimeoffset(3) NULL,
    close_reason  nvarchar(30)      NULL CONSTRAINT ck_alert_close_reason CHECK (close_reason IN ('resolved', 'band_changed')),
    CONSTRAINT ck_alert_closed CHECK (
        (closed_at IS NULL AND close_reason IS NULL) OR (closed_at IS NOT NULL AND close_reason IS NOT NULL)),
    CONSTRAINT ck_alert_renewal CHECK (
        ([rule] IN ('license_end', 'license_billing') AND band IS NOT NULL AND target_date IS NOT NULL AND license_id IS NOT NULL)
        OR ([rule] NOT IN ('license_end', 'license_billing') AND band IS NULL AND target_date IS NULL)),
    CONSTRAINT ck_alert_band_changed CHECK (close_reason <> 'band_changed' OR [rule] IN ('license_end', 'license_billing')),
    CONSTRAINT ck_alert_seen CHECK (last_seen_at >= opened_at AND (closed_at IS NULL OR closed_at >= opened_at))
);

-- At most one open alert per identity (FR-019); the deduplication of every run rests on it.
CREATE UNIQUE INDEX ux_alert_open_key ON dbo.alert (dedup_key) WHERE closed_at IS NULL;
CREATE INDEX ix_alert_rule_open ON dbo.alert ([rule]) INCLUDE (dedup_key) WHERE closed_at IS NULL;
CREATE INDEX ix_alert_license ON dbo.alert (license_id);
CREATE INDEX ix_alert_person ON dbo.alert (person_id);
CREATE INDEX ix_alert_asset ON dbo.alert (asset_id);
CREATE INDEX ix_alert_closed_at ON dbo.alert (closed_at);

-- Append-only: a read mark is never removed (research R8).
CREATE TABLE dbo.alert_read (
    alert_id  bigint            NOT NULL CONSTRAINT fk_alert_read_alert REFERENCES dbo.alert (id),
    username  nvarchar(320)     NOT NULL,
    read_at   datetimeoffset(3) NOT NULL,
    CONSTRAINT pk_alert_read PRIMARY KEY (alert_id, username)
);
