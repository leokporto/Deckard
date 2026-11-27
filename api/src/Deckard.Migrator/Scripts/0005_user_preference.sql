-- 0005: per-user interface preference (feature 006, research R1).
-- Purely additive: one new table. No existing structure changes.
-- A configuration row, not a link table: updated in place, never deleted. No row = follow the system theme.

CREATE TABLE dbo.user_preference (
    user_oid    uniqueidentifier NOT NULL CONSTRAINT pk_user_preference PRIMARY KEY,
    theme       varchar(10)      NOT NULL CONSTRAINT ck_user_preference_theme CHECK (theme IN ('light', 'dark')),
    updated_at  datetime2(3)     NOT NULL,
    updated_by  nvarchar(256)    NOT NULL
);
