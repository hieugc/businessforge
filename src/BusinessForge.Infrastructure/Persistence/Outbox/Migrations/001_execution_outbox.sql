CREATE TABLE bf_execution_outbox (
    workspace_id uuid NOT NULL,
    project_id varchar(128) NOT NULL,
    message_id uuid NOT NULL,
    command_key varchar(200) NOT NULL,
    event_type varchar(128) NOT NULL,
    event_version varchar(128) NOT NULL,
    payload jsonb NOT NULL,
    trace_id varchar(128) NOT NULL,
    correlation_id varchar(128),
    created_at timestamptz NOT NULL DEFAULT clock_timestamp(),
    next_at timestamptz NOT NULL DEFAULT clock_timestamp(),
    lease_until timestamptz,
    sent_at timestamptz,
    attempt integer NOT NULL DEFAULT 0 CHECK (attempt >= 0),
    fence bigint NOT NULL DEFAULT 0 CHECK (fence >= 0),
    state varchar(16) NOT NULL DEFAULT 'ready' CHECK (state IN ('ready', 'claimed', 'sent', 'dead-letter')),
    outcome_code varchar(64),
    PRIMARY KEY (workspace_id, project_id, message_id),
    UNIQUE (workspace_id, project_id, command_key),
    CHECK ((state = 'claimed') = (lease_until IS NOT NULL)),
    CHECK ((state = 'sent') = (sent_at IS NOT NULL))
);

CREATE INDEX bf_execution_outbox_ready ON bf_execution_outbox (workspace_id, project_id, next_at, message_id)
    WHERE state = 'ready';
CREATE INDEX bf_execution_outbox_claimed ON bf_execution_outbox (workspace_id, project_id, lease_until)
    WHERE state = 'claimed';

CREATE TABLE bf_execution_inbox (
    workspace_id uuid NOT NULL,
    project_id varchar(128) NOT NULL,
    consumer_id varchar(128) NOT NULL,
    message_id uuid NOT NULL,
    processed_at timestamptz NOT NULL DEFAULT clock_timestamp(),
    PRIMARY KEY (workspace_id, project_id, consumer_id, message_id)
);
