-- Script de inicialização do banco de dados

-- Criar uma tabela de exemplo
CREATE TABLE IF NOT EXISTS events (
    id SERIAL PRIMARY KEY,
    event_type VARCHAR(50),
    event_data JSONB,
    created_at TIMESTAMP DEFAULT NOW()
);

-- Criar uma função para enviar notificações
CREATE OR REPLACE FUNCTION notify_event() RETURNS TRIGGER AS $$
BEGIN
    PERFORM pg_notify(
        'test_channel',
        json_build_object(
            'operation', TG_OP,
            'id', NEW.id,
            'event_type', NEW.event_type,
            'created_at', NEW.created_at
        )::text
    );
    RETURN NEW;
END;
$$ LANGUAGE plpgsql;

-- Criar trigger para notificar em inserções
CREATE TRIGGER event_notify_trigger
    AFTER INSERT ON events
    FOR EACH ROW
    EXECUTE FUNCTION notify_event();

-- Inserir alguns dados de exemplo
INSERT INTO events (event_type, event_data) VALUES
    ('user_created', '{"user_id": 1, "username": "joao"}'),
    ('order_placed', '{"order_id": 100, "total": 299.90}');