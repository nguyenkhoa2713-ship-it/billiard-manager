CREATE TABLE IF NOT EXISTS accounts (
    id                   INT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    username             VARCHAR(32)  NOT NULL,
    full_name            VARCHAR(100) NOT NULL,
    password_hash        TEXT         NOT NULL,
    role                 SMALLINT     NOT NULL CHECK (role BETWEEN 0 AND 2),
    is_active            BOOLEAN      NOT NULL DEFAULT TRUE,
    must_change_password BOOLEAN      NOT NULL DEFAULT TRUE,
    failed_attempts      INT          NOT NULL DEFAULT 0,
    locked_until         TIMESTAMPTZ  NULL,
    security_stamp       CHAR(32)     NOT NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS ux_accounts_username ON accounts (lower(username));

CREATE TABLE IF NOT EXISTS billiard_tables (
    id             INT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    name           VARCHAR(100)  NOT NULL UNIQUE,
    type           VARCHAR(20)   NOT NULL,
    price_per_hour NUMERIC(12,0) NOT NULL CHECK (price_per_hour > 0),
    status         VARCHAR(20)   NOT NULL DEFAULT 'Trống'
        CHECK (status IN ('Trống', 'Đang chơi', 'Bảo trì'))
);

INSERT INTO billiard_tables (name, type, price_per_hour)
VALUES ('Bàn Pool 1', 'Pool', 60000), ('Bàn Pool 2', 'Pool', 60000),
       ('Bàn Carom 1', 'Carom', 50000), ('Bàn Snooker 1', 'Snooker', 90000),
       ('Bàn VIP 1', 'Pool', 80000)
ON CONFLICT (name) DO NOTHING;

CREATE TABLE IF NOT EXISTS products (
    id        INT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    name      VARCHAR(100)  NOT NULL UNIQUE,
    unit      VARCHAR(20)   NOT NULL,
    price     NUMERIC(12,0) NOT NULL CHECK (price > 0),
    stock     INT           NOT NULL CHECK (stock >= 0),
    is_active BOOLEAN       NOT NULL DEFAULT TRUE
);
INSERT INTO products (name, unit, price, stock)
VALUES ('Sting dâu', 'Lon', 15000, 100), ('Coca Cola', 'Lon', 12000, 100),
       ('Nước suối', 'Chai', 10000, 50), ('Mì trứng', 'Đĩa', 25000, 30)
ON CONFLICT (name) DO NOTHING;

CREATE TABLE IF NOT EXISTS play_sessions (
    id             INT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    table_id       INT           NOT NULL REFERENCES billiard_tables(id),
    opened_by      INT           NOT NULL REFERENCES accounts(id),
    started_at     TIMESTAMPTZ   NOT NULL,
    price_per_hour NUMERIC(12,0) NOT NULL,
    ended_at       TIMESTAMPTZ   NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS ux_one_open_session ON play_sessions (table_id) WHERE ended_at IS NULL;

CREATE TABLE IF NOT EXISTS order_lines (
    id           INT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    session_id   INT           NOT NULL REFERENCES play_sessions(id),
    product_id   INT           NOT NULL REFERENCES products(id),
    product_name VARCHAR(100)  NOT NULL,
    unit_price   NUMERIC(12,0) NOT NULL,
    quantity     INT           NOT NULL CHECK (quantity > 0),
    removed      BOOLEAN       NOT NULL DEFAULT FALSE
);

CREATE TABLE IF NOT EXISTS shifts (
    id            INT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    user_id       INT           NOT NULL REFERENCES accounts(id),
    opened_at     TIMESTAMPTZ   NOT NULL,
    opening_cash  NUMERIC(12,0) NOT NULL CHECK (opening_cash >= 0),
    closed_at     TIMESTAMPTZ   NULL,
    expected_cash NUMERIC(14,0) NULL,
    counted_cash  NUMERIC(12,0) NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS ux_one_open_shift ON shifts (user_id) WHERE closed_at IS NULL;

CREATE TABLE IF NOT EXISTS invoices (
    id                INT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    session_id        INT           NOT NULL UNIQUE REFERENCES play_sessions(id),
    table_name        VARCHAR(100)  NOT NULL,
    created_by        INT           NOT NULL REFERENCES accounts(id),
    shift_id          INT           NOT NULL REFERENCES shifts(id),
    created_at        TIMESTAMPTZ   NOT NULL,
    hour_amount       NUMERIC(14,0) NOT NULL,
    service_amount    NUMERIC(14,0) NOT NULL,
    discount          NUMERIC(14,0) NOT NULL CHECK (discount >= 0),
    discount_reason   VARCHAR(200)  NOT NULL,
    method            SMALLINT      NOT NULL,
    status            SMALLINT      NOT NULL,
    void_reason       VARCHAR(200)  NOT NULL,
    void_requested_by INT           NULL REFERENCES accounts(id),
    void_decided_by   INT           NULL REFERENCES accounts(id)
);

CREATE TABLE IF NOT EXISTS audit_log (
    id            INT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    at            TIMESTAMPTZ NOT NULL,
    user_id       INT         NULL,
    username      VARCHAR(32) NOT NULL,
    action        VARCHAR(100) NOT NULL,
    detail        TEXT        NOT NULL,
    previous_hash TEXT        NOT NULL,
    hash          TEXT        NOT NULL
);

-- Xác thực 2 lớp (khóa lưu ở dạng đã mã hóa)
ALTER TABLE accounts ADD COLUMN IF NOT EXISTS totp_secret TEXT NULL;
ALTER TABLE accounts ADD COLUMN IF NOT EXISTS totp_last_step BIGINT NOT NULL DEFAULT 0;
