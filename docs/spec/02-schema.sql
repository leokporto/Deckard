-- =============================================================================
-- Spin ITAM - Schema autoritativo (PostgreSQL 17)
-- =============================================================================
-- Este arquivo e o retrato completo do schema esperado ao final do MVP.
-- Ele NAO e executado diretamente. Os scripts em
-- src/Spin.Itam.Migrator/Scripts/NNNN_*.sql devem produzir exatamente
-- este resultado.
--
-- Regras:
--  - Script ja aplicado nunca e editado. Mudanca = script novo.
--  - Este arquivo e atualizado junto com cada script novo.
--  - snake_case em tudo. Sem prefixo tb_/sp_.
-- =============================================================================

CREATE EXTENSION IF NOT EXISTS btree_gist;   -- exclusion constraints com "=" em int
CREATE EXTENSION IF NOT EXISTS citext;       -- e-mail case-insensitive

-- =============================================================================
-- ENUMS
-- =============================================================================

CREATE TYPE record_source     AS ENUM ('manual', 'entra');

CREATE TYPE asset_type        AS ENUM ('notebook', 'desktop', 'physical_server', 'virtual_server',
                                       'firewall', 'router', 'switch', 'access_point',
                                       'monitor', 'phone', 'other');

CREATE TYPE asset_status      AS ENUM ('in_stock', 'in_use', 'in_repair', 'retired', 'lost');

CREATE TYPE assignment_end_reason AS ENUM ('returned', 'transferred', 'lost', 'stolen',
                                           'disposed', 'correction');

CREATE TYPE license_metric    AS ENUM ('per_user', 'per_device', 'per_core', 'concurrent',
                                       'site', 'free');

CREATE TYPE batch_operation_type AS ENUM ('assign', 'revoke');

CREATE TYPE notification_severity AS ENUM ('info', 'warning', 'critical');

CREATE TYPE sync_status       AS ENUM ('running', 'succeeded', 'failed');

CREATE TYPE audit_action      AS ENUM ('INSERT', 'UPDATE', 'DELETE');

-- =============================================================================
-- FUNCOES DE INFRAESTRUTURA
-- =============================================================================

-- Mantem updated_at e row_version. Aplicada a toda tabela de cadastro.
CREATE OR REPLACE FUNCTION fn_touch_row() RETURNS trigger AS $$
BEGIN
    NEW.updated_at  := now();
    NEW.row_version := OLD.row_version + 1;
    RETURN NEW;
END;
$$ LANGUAGE plpgsql;

-- Trilha de auditoria generica.
-- A aplicacao deve executar, por transacao de escrita:
--     SET LOCAL app.actor = '<upn do usuario autenticado>';
CREATE OR REPLACE FUNCTION fn_audit() RETURNS trigger AS $$
DECLARE
    v_actor text := coalesce(current_setting('app.actor', true), 'system');
BEGIN
    IF TG_OP = 'INSERT' THEN
        INSERT INTO audit_log (table_name, record_id, action, changed_by, new_data)
        VALUES (TG_TABLE_NAME, NEW.id, 'INSERT', v_actor, to_jsonb(NEW));
        RETURN NEW;
    ELSIF TG_OP = 'UPDATE' THEN
        IF to_jsonb(NEW) IS DISTINCT FROM to_jsonb(OLD) THEN
            INSERT INTO audit_log (table_name, record_id, action, changed_by, old_data, new_data)
            VALUES (TG_TABLE_NAME, NEW.id, 'UPDATE', v_actor, to_jsonb(OLD), to_jsonb(NEW));
        END IF;
        RETURN NEW;
    ELSE
        INSERT INTO audit_log (table_name, record_id, action, changed_by, old_data)
        VALUES (TG_TABLE_NAME, OLD.id, 'DELETE', v_actor, to_jsonb(OLD));
        RETURN OLD;
    END IF;
END;
$$ LANGUAGE plpgsql;

-- =============================================================================
-- AUDITORIA
-- =============================================================================

CREATE TABLE audit_log (
    id          bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    table_name  text         NOT NULL,
    record_id   bigint       NOT NULL,
    action      audit_action NOT NULL,
    changed_by  text         NOT NULL,
    changed_at  timestamptz  NOT NULL DEFAULT now(),
    old_data    jsonb,
    new_data    jsonb
);

CREATE INDEX ix_audit_log_record  ON audit_log (table_name, record_id, changed_at DESC);
CREATE INDEX ix_audit_log_changed ON audit_log (changed_at DESC);

-- =============================================================================
-- PESSOAS
-- =============================================================================

CREATE TABLE person (
    id               int GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    entra_object_id  uuid           UNIQUE,
    display_name     text           NOT NULL,
    email            citext         NOT NULL UNIQUE,
    department       text,
    job_title        text,
    employee_id      text,
    cost_center      text,                       -- proprio do sistema
    internal_notes   text,                       -- proprio do sistema
    is_active        boolean        NOT NULL DEFAULT true,
    source           record_source  NOT NULL DEFAULT 'manual',
    last_synced_at   timestamptz,
    created_at       timestamptz    NOT NULL DEFAULT now(),
    updated_at       timestamptz    NOT NULL DEFAULT now(),
    row_version      bigint         NOT NULL DEFAULT 1,

    CONSTRAINT ck_person_entra_source
        CHECK (source <> 'entra' OR entra_object_id IS NOT NULL)
);

CREATE INDEX ix_person_active     ON person (is_active) WHERE is_active;
CREATE INDEX ix_person_department ON person (department);

CREATE TRIGGER tg_person_touch BEFORE UPDATE ON person
    FOR EACH ROW EXECUTE FUNCTION fn_touch_row();
CREATE TRIGGER tg_person_audit AFTER INSERT OR UPDATE OR DELETE ON person
    FOR EACH ROW EXECUTE FUNCTION fn_audit();

-- =============================================================================
-- ATIVOS
-- =============================================================================

CREATE TABLE asset (
    id               int GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    asset_tag        text          NOT NULL UNIQUE,     -- ex.: SPIN-NB-014
    asset_type       asset_type    NOT NULL,
    status           asset_status  NOT NULL DEFAULT 'in_stock',
    manufacturer     text,
    model            text,
    serial_number    text UNIQUE,
    parent_asset_id  int REFERENCES asset (id) ON DELETE SET NULL,
    location         text,
    cost_center      text,
    purchase_date    date,
    purchase_cost    numeric(14,2),
    currency         char(3)       NOT NULL DEFAULT 'BRL',
    warranty_end     date,
    supplier         text,
    invoice_ref      text,
    notes            text,
    attributes       jsonb         NOT NULL DEFAULT '{}'::jsonb,
    created_at       timestamptz   NOT NULL DEFAULT now(),
    updated_at       timestamptz   NOT NULL DEFAULT now(),
    row_version      bigint        NOT NULL DEFAULT 1,

    CONSTRAINT ck_asset_no_self_parent CHECK (parent_asset_id IS DISTINCT FROM id)
);

CREATE INDEX ix_asset_status     ON asset (status);
CREATE INDEX ix_asset_type       ON asset (asset_type);
CREATE INDEX ix_asset_parent     ON asset (parent_asset_id);
CREATE INDEX ix_asset_warranty   ON asset (warranty_end) WHERE warranty_end IS NOT NULL;
CREATE INDEX ix_asset_attributes ON asset USING gin (attributes);

CREATE TRIGGER tg_asset_touch BEFORE UPDATE ON asset
    FOR EACH ROW EXECUTE FUNCTION fn_touch_row();
CREATE TRIGGER tg_asset_audit AFTER INSERT OR UPDATE OR DELETE ON asset
    FOR EACH ROW EXECUTE FUNCTION fn_audit();

-- =============================================================================
-- ASSIGNMENT (append-only, intervalo semiaberto [from, to))
-- =============================================================================

CREATE TABLE assignment (
    id             bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    asset_id       int         NOT NULL REFERENCES asset (id),
    person_id      int         NOT NULL REFERENCES person (id),
    assigned_from  timestamptz NOT NULL DEFAULT now(),
    assigned_to    timestamptz,
    end_reason     assignment_end_reason,
    assigned_by    text        NOT NULL,
    ended_by       text,
    notes          text,
    created_at     timestamptz NOT NULL DEFAULT now(),

    CONSTRAINT ck_assignment_interval
        CHECK (assigned_to IS NULL OR assigned_to > assigned_from),
    CONSTRAINT ck_assignment_end_reason
        CHECK ((assigned_to IS NULL) = (end_reason IS NULL)),

    -- Um ativo nunca tem dois titulares no mesmo instante.
    CONSTRAINT ux_assignment_no_overlap
        EXCLUDE USING gist (
            asset_id WITH =,
            tstzrange(assigned_from, assigned_to) WITH &&
        )
);

CREATE INDEX ix_assignment_asset  ON assignment (asset_id, assigned_from DESC);
CREATE INDEX ix_assignment_person ON assignment (person_id, assigned_from DESC);
CREATE INDEX ix_assignment_open   ON assignment (asset_id) WHERE assigned_to IS NULL;

-- =============================================================================
-- SOFTWARE
-- =============================================================================

CREATE TABLE software_product (
    id                    int GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    vendor                text           NOT NULL,
    name                  text           NOT NULL,
    edition               text,
    license_metric        license_metric NOT NULL,
    is_subscription       boolean        NOT NULL DEFAULT true,
    entra_sku_part_number text UNIQUE,           -- ex.: SPE_E3. Preenchido => gerenciado pelo sync
    entra_sku_id          uuid UNIQUE,
    vendor_portal_url     text,
    notes                 text,
    is_active             boolean        NOT NULL DEFAULT true,
    created_at            timestamptz    NOT NULL DEFAULT now(),
    updated_at            timestamptz    NOT NULL DEFAULT now(),
    row_version           bigint         NOT NULL DEFAULT 1,

    CONSTRAINT ux_software_product_identity UNIQUE (vendor, name, edition)
);

CREATE TRIGGER tg_software_product_touch BEFORE UPDATE ON software_product
    FOR EACH ROW EXECUTE FUNCTION fn_touch_row();
CREATE TRIGGER tg_software_product_audit AFTER INSERT OR UPDATE OR DELETE ON software_product
    FOR EACH ROW EXECUTE FUNCTION fn_audit();

CREATE TABLE license_entitlement (
    id                  int GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    software_product_id int           NOT NULL REFERENCES software_product (id),
    quantity            int           NOT NULL,
    start_date          date,
    expiry_date         date,                     -- NULL = perpetua
    auto_renew          boolean       NOT NULL DEFAULT false,
    contract_ref        text,
    supplier            text,
    unit_cost           numeric(14,2),
    currency            char(3)       NOT NULL DEFAULT 'BRL',
    billing_period      text,                     -- monthly | annual | perpetual
    source              record_source NOT NULL DEFAULT 'manual',
    last_synced_at      timestamptz,
    notes               text,
    created_at          timestamptz   NOT NULL DEFAULT now(),
    updated_at          timestamptz   NOT NULL DEFAULT now(),
    row_version         bigint        NOT NULL DEFAULT 1,

    CONSTRAINT ck_entitlement_quantity CHECK (quantity > 0),
    CONSTRAINT ck_entitlement_dates
        CHECK (start_date IS NULL OR expiry_date IS NULL OR expiry_date >= start_date)
);

CREATE INDEX ix_entitlement_product ON license_entitlement (software_product_id);
CREATE INDEX ix_entitlement_expiry  ON license_entitlement (expiry_date)
    WHERE expiry_date IS NOT NULL;

CREATE TRIGGER tg_entitlement_touch BEFORE UPDATE ON license_entitlement
    FOR EACH ROW EXECUTE FUNCTION fn_touch_row();
CREATE TRIGGER tg_entitlement_audit AFTER INSERT OR UPDATE OR DELETE ON license_entitlement
    FOR EACH ROW EXECUTE FUNCTION fn_audit();

-- =============================================================================
-- OPERACOES EM LOTE
-- =============================================================================

CREATE TABLE license_batch_operation (
    id               bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    entitlement_id   int                  NOT NULL REFERENCES license_entitlement (id),
    operation_type   batch_operation_type NOT NULL,
    performed_by     text                 NOT NULL,
    performed_at     timestamptz          NOT NULL DEFAULT now(),
    target_count     int                  NOT NULL,
    succeeded_count  int                  NOT NULL,
    skipped_count    int                  NOT NULL DEFAULT 0,
    note             text,
    undone_at        timestamptz,
    undone_by        text,

    CONSTRAINT ck_batch_undone CHECK ((undone_at IS NULL) = (undone_by IS NULL))
);

CREATE INDEX ix_batch_entitlement ON license_batch_operation (entitlement_id, performed_at DESC);

-- =============================================================================
-- ALLOCATION (append-only, mesma semantica temporal de assignment)
-- =============================================================================

CREATE TABLE license_allocation (
    id                 bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    entitlement_id     int         NOT NULL REFERENCES license_entitlement (id),
    person_id          int REFERENCES person (id),
    asset_id           int REFERENCES asset (id),
    allocated_from     timestamptz NOT NULL DEFAULT now(),
    allocated_to       timestamptz,
    end_reason         assignment_end_reason,
    allocated_by       text        NOT NULL,
    ended_by           text,
    batch_operation_id bigint REFERENCES license_batch_operation (id),
    notes              text,
    created_at         timestamptz NOT NULL DEFAULT now(),

    CONSTRAINT ck_allocation_target
        CHECK (person_id IS NOT NULL OR asset_id IS NOT NULL),
    CONSTRAINT ck_allocation_interval
        CHECK (allocated_to IS NULL OR allocated_to > allocated_from),
    CONSTRAINT ck_allocation_end_reason
        CHECK ((allocated_to IS NULL) = (end_reason IS NULL)),

    -- Mesma pessoa nao acumula duas licencas abertas da mesma entitlement.
    CONSTRAINT ux_allocation_person_no_overlap
        EXCLUDE USING gist (
            entitlement_id WITH =,
            person_id      WITH =,
            tstzrange(allocated_from, allocated_to) WITH &&
        ) WHERE (person_id IS NOT NULL),

    CONSTRAINT ux_allocation_asset_no_overlap
        EXCLUDE USING gist (
            entitlement_id WITH =,
            asset_id       WITH =,
            tstzrange(allocated_from, allocated_to) WITH &&
        ) WHERE (asset_id IS NOT NULL)
);

CREATE INDEX ix_allocation_entitlement ON license_allocation (entitlement_id, allocated_from DESC);
CREATE INDEX ix_allocation_person      ON license_allocation (person_id, allocated_from DESC);
CREATE INDEX ix_allocation_open        ON license_allocation (entitlement_id)
    WHERE allocated_to IS NULL;
CREATE INDEX ix_allocation_batch       ON license_allocation (batch_operation_id)
    WHERE batch_operation_id IS NOT NULL;

-- =============================================================================
-- SINCRONIZACAO E JOBS
-- =============================================================================

CREATE TABLE sync_run (
    id              bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    source          text        NOT NULL,          -- entra_users | entra_licenses
    trigger         text        NOT NULL,          -- schedule | manual
    started_at      timestamptz NOT NULL DEFAULT now(),
    finished_at     timestamptz,
    status          sync_status NOT NULL DEFAULT 'running',
    items_processed int         NOT NULL DEFAULT 0,
    items_created   int         NOT NULL DEFAULT 0,
    items_updated   int         NOT NULL DEFAULT 0,
    error_message   text,
    triggered_by    text
);

CREATE INDEX ix_sync_run_source ON sync_run (source, started_at DESC);

CREATE TABLE job_run (
    id            bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    job_name      text        NOT NULL,
    scheduled_for date        NOT NULL,            -- data local America/Sao_Paulo
    started_at    timestamptz NOT NULL DEFAULT now(),
    finished_at   timestamptz,
    status        sync_status NOT NULL DEFAULT 'running',
    error_message text,

    -- Garante execucao unica por dia mesmo com restart de container.
    CONSTRAINT ux_job_run_daily UNIQUE (job_name, scheduled_for)
);

-- =============================================================================
-- NOTIFICACOES
-- =============================================================================

CREATE TABLE notification (
    id           bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    kind         text                  NOT NULL,   -- license_expiring | shelfware | ...
    severity     notification_severity NOT NULL,
    title        text                  NOT NULL,
    body         text                  NOT NULL,
    entity_type  text,                             -- asset | person | entitlement
    entity_id    int,
    dedup_key    text                  NOT NULL,
    created_at   timestamptz           NOT NULL DEFAULT now(),
    emailed_at   timestamptz,
    read_at      timestamptz,
    read_by      text,
    resolved_at  timestamptz
);

-- Uma notificacao aberta por condicao. Reemite so depois de resolvida.
CREATE UNIQUE INDEX ux_notification_open_dedup
    ON notification (dedup_key) WHERE resolved_at IS NULL;

CREATE INDEX ix_notification_unread
    ON notification (created_at DESC) WHERE read_at IS NULL AND resolved_at IS NULL;

-- =============================================================================
-- VIEWS
-- =============================================================================

-- Disponibilidade calculada. Nunca armazenar contador.
CREATE VIEW v_entitlement_availability AS
SELECT
    e.id                     AS entitlement_id,
    e.software_product_id,
    sp.vendor,
    sp.name                  AS product_name,
    sp.edition,
    sp.license_metric,
    e.quantity,
    e.expiry_date,
    count(a.id) FILTER (WHERE a.allocated_to IS NULL) AS allocated,
    e.quantity - count(a.id) FILTER (WHERE a.allocated_to IS NULL) AS available,
    sp.license_metric IN ('per_user', 'per_device') AS is_calculable
FROM license_entitlement e
JOIN software_product sp ON sp.id = e.software_product_id
LEFT JOIN license_allocation a ON a.entitlement_id = e.id
GROUP BY e.id, sp.id;

-- Titular corrente de cada ativo.
CREATE VIEW v_asset_current_holder AS
SELECT
    ast.id            AS asset_id,
    ast.asset_tag,
    ast.asset_type,
    ast.status,
    a.id              AS assignment_id,
    a.person_id,
    p.display_name    AS holder_name,
    p.email           AS holder_email,
    a.assigned_from
FROM asset ast
LEFT JOIN assignment a ON a.asset_id = ast.id AND a.assigned_to IS NULL
LEFT JOIN person p     ON p.id = a.person_id;

-- =============================================================================
-- FUNCOES AS-OF
-- =============================================================================

-- Inventario de ativos atribuidos em determinado instante.
CREATE OR REPLACE FUNCTION fn_assets_as_of(p_as_of timestamptz)
RETURNS TABLE (
    asset_id     int,
    asset_tag    text,
    asset_type   asset_type,
    person_id    int,
    holder_name  text,
    holder_email citext,
    assigned_from timestamptz,
    assigned_to   timestamptz,
    end_reason    assignment_end_reason
) AS $$
    SELECT ast.id, ast.asset_tag, ast.asset_type,
           p.id, p.display_name, p.email,
           a.assigned_from, a.assigned_to, a.end_reason
    FROM assignment a
    JOIN asset  ast ON ast.id = a.asset_id
    JOIN person p   ON p.id   = a.person_id
    WHERE a.assigned_from <= p_as_of
      AND (a.assigned_to IS NULL OR a.assigned_to > p_as_of);
$$ LANGUAGE sql STABLE;

-- Licencas alocadas em determinado instante.
CREATE OR REPLACE FUNCTION fn_allocations_as_of(p_as_of timestamptz)
RETURNS TABLE (
    entitlement_id int,
    product_name   text,
    person_id      int,
    holder_name    text,
    asset_id       int,
    allocated_from timestamptz,
    allocated_to   timestamptz
) AS $$
    SELECT e.id, sp.name, p.id, p.display_name, al.asset_id,
           al.allocated_from, al.allocated_to
    FROM license_allocation al
    JOIN license_entitlement e ON e.id = al.entitlement_id
    JOIN software_product sp   ON sp.id = e.software_product_id
    LEFT JOIN person p         ON p.id = al.person_id
    WHERE al.allocated_from <= p_as_of
      AND (al.allocated_to IS NULL OR al.allocated_to > p_as_of);
$$ LANGUAGE sql STABLE;
