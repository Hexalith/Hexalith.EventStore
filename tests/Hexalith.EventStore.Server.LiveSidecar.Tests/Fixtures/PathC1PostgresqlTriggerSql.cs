namespace Hexalith.EventStore.Server.LiveSidecar.Tests.Fixtures;

/// <summary>
/// Test-only reference AD-5 PL/pgSQL trigger contract for the disposable Path C1 PostgreSQL
/// candidate-feasibility suite. Never referenced by <c>src/</c>; serves as the concrete handoff
/// template for Platform's DBA/migration-role trigger (Stories 5.6/5.7).
/// </summary>
internal static class PathC1PostgresqlTriggerSql
{
    /// <summary>Barrier name controlling event write-once enforcement (<c>BEFORE UPDATE</c> on <c>:events:*</c>).</summary>
    public const string WriteOnceBarrier = "write_once";

    /// <summary>Barrier name controlling <c>:metadata</c> <c>stateRevision</c> CAS and non-regressing <c>currentSequence</c>.</summary>
    public const string StateRevisionCasBarrier = "state_revision_cas";

    /// <summary>Barrier name controlling <c>expiredate</c>/TTL rejection.</summary>
    public const string TtlRejectBarrier = "ttl_reject";

    /// <summary>Barrier name controlling authorized-erasure delete, <c>sourceErasurePending</c>, and post-erasure fences.</summary>
    public const string ErasureGateBarrier = "erasure_gate";

    /// <summary>
    /// Installs the test-only barrier-control table and reference AD-5 PL/pgSQL trigger on Dapr's
    /// <c>public.state</c> table. Retryable write-once and revision-CAS conflicts raise
    /// <c>ERRCODE = '40001'</c>; permanent contract violations raise <c>ERRCODE = 'P0001'</c>.
    /// </summary>
    public const string InstallScript = """
        CREATE TABLE IF NOT EXISTS public.path_c1_test_barriers (
            barrier_name text PRIMARY KEY,
            enabled boolean NOT NULL
        );

        INSERT INTO public.path_c1_test_barriers (barrier_name, enabled) VALUES
            ('write_once', true),
            ('state_revision_cas', true),
            ('ttl_reject', true),
            ('erasure_gate', true)
        ON CONFLICT (barrier_name) DO UPDATE SET enabled = true;

        CREATE OR REPLACE FUNCTION public.path_c1_barrier_enabled(target_barrier text)
        RETURNS boolean
        LANGUAGE sql
        STABLE
        AS $$
            SELECT COALESCE(
                (SELECT enabled FROM public.path_c1_test_barriers WHERE barrier_name = target_barrier),
                true
            );
        $$;

        CREATE OR REPLACE FUNCTION public.path_c1_enforce_actor_state()
        RETURNS trigger
        LANGUAGE plpgsql
        AS $$
        DECLARE
            target_key text;
            app_id text;
            actor_type text;
            actor_id text;
            actor_prefix text;
            state_key text;
            metadata_key text;
            erasure_key text;
            is_metadata_key boolean;
            is_event_key boolean;
            new_doc jsonb;
            old_doc jsonb;
            erasure_doc jsonb;
            meta_doc jsonb;
            new_rev_text text;
            old_rev_text text;
            new_seq_text text;
            old_seq_text text;
            new_rev bigint;
            old_rev bigint;
            new_seq bigint;
            old_seq bigint;
            new_erasure_pending boolean;
            old_erasure_pending boolean;
            row_exists boolean;
        BEGIN
            target_key := CASE WHEN TG_OP = 'DELETE' THEN OLD.key ELSE NEW.key END;
            app_id := split_part(target_key, '||', 1);
            actor_type := split_part(target_key, '||', 2);
            actor_id := split_part(target_key, '||', 3);

            -- Enforce only Dapr actor state keys ({appId}||{actorType}||{actorId}||{stateKey}).
            IF app_id = '' OR actor_type = '' OR actor_id = '' THEN
                RETURN CASE WHEN TG_OP = 'DELETE' THEN OLD ELSE NEW END;
            END IF;

            actor_prefix := app_id || '||' || actor_type || '||' || actor_id;
            IF length(target_key) <= length(actor_prefix) + 2
                OR substr(target_key, length(actor_prefix) + 1, 2) <> '||' THEN
                RETURN CASE WHEN TG_OP = 'DELETE' THEN OLD ELSE NEW END;
            END IF;

            state_key := substr(target_key, length(actor_prefix) + 3);
            metadata_key := actor_prefix || '||' || actor_id || ':metadata';
            erasure_key := actor_prefix || '||effect_erasure_progress';
            is_metadata_key := (state_key = actor_id || ':metadata');
            is_event_key := (left(state_key, length(actor_id) + 8) = actor_id || ':events:');

            IF TG_OP = 'INSERT' THEN
                IF public.path_c1_barrier_enabled('ttl_reject') AND NEW.expiredate IS NOT NULL THEN
                    RAISE EXCEPTION 'Path C1 contract violation: expiredate/TTL is prohibited on actor state key %', NEW.key
                        USING ERRCODE = 'P0001';
                END IF;

                IF public.path_c1_barrier_enabled('erasure_gate') AND NEW.key <> erasure_key THEN
                    SELECT value::jsonb INTO erasure_doc FROM public.state WHERE key = erasure_key;
                    IF erasure_doc IS NOT NULL AND COALESCE((erasure_doc ->> 'completed')::boolean, false) THEN
                        RAISE EXCEPTION 'Path C1 contract violation: post-erasure insert prohibited for actor %', actor_id
                            USING ERRCODE = 'P0001';
                    END IF;

                    IF is_event_key THEN
                        SELECT value::jsonb INTO meta_doc FROM public.state WHERE key = metadata_key;
                        IF meta_doc IS NOT NULL AND COALESCE((meta_doc ->> 'sourceErasurePending')::boolean, false) THEN
                            RAISE EXCEPTION 'Path C1 contract violation: event insert prohibited while sourceErasurePending is true for actor %', actor_id
                                USING ERRCODE = 'P0001';
                        END IF;
                    END IF;
                END IF;

                IF is_metadata_key THEN
                    SELECT EXISTS(SELECT 1 FROM public.state WHERE key = NEW.key) INTO row_exists;
                    IF NOT row_exists THEN
                        new_doc := NEW.value::jsonb;
                        IF jsonb_typeof(new_doc) <> 'object' THEN
                            RAISE EXCEPTION 'Path C1 contract violation: metadata value must be a JSON object'
                                USING ERRCODE = 'P0001';
                        END IF;

                        IF public.path_c1_barrier_enabled('state_revision_cas') THEN
                            new_rev_text := new_doc ->> 'stateRevision';
                            IF NOT (new_doc ? 'stateRevision')
                                OR jsonb_typeof(new_doc -> 'stateRevision') <> 'number'
                                OR new_rev_text IS NULL
                                OR new_rev_text !~ '^[0-9]+$' THEN
                                RAISE EXCEPTION 'Path C1 contract violation: metadata insert requires integer stateRevision = 1'
                                    USING ERRCODE = 'P0001';
                            END IF;
                            new_rev := new_rev_text::bigint;
                            IF new_rev <> 1 THEN
                                RAISE EXCEPTION 'Path C1 contract violation: initial metadata insert requires stateRevision = 1 (got %)', new_rev
                                    USING ERRCODE = 'P0001';
                            END IF;

                            new_seq_text := new_doc ->> 'currentSequence';
                            IF NOT (new_doc ? 'currentSequence')
                                OR jsonb_typeof(new_doc -> 'currentSequence') <> 'number'
                                OR new_seq_text IS NULL
                                OR new_seq_text !~ '^[0-9]+$' THEN
                                RAISE EXCEPTION 'Path C1 contract violation: metadata insert requires non-negative integer currentSequence'
                                    USING ERRCODE = 'P0001';
                            END IF;
                        END IF;

                        IF public.path_c1_barrier_enabled('erasure_gate') THEN
                            IF COALESCE((new_doc ->> 'sourceErasurePending')::boolean, false) THEN
                                RAISE EXCEPTION 'Path C1 contract violation: cannot insert metadata with sourceErasurePending=true'
                                    USING ERRCODE = 'P0001';
                            END IF;
                        END IF;
                    END IF;
                END IF;

                RETURN NEW;
            END IF;

            IF TG_OP = 'UPDATE' THEN
                IF public.path_c1_barrier_enabled('ttl_reject') AND NEW.expiredate IS NOT NULL THEN
                    RAISE EXCEPTION 'Path C1 contract violation: expiredate/TTL is prohibited on actor state key %', NEW.key
                        USING ERRCODE = 'P0001';
                END IF;

                IF public.path_c1_barrier_enabled('erasure_gate') THEN
                    IF NEW.key = erasure_key THEN
                        old_doc := OLD.value::jsonb;
                        IF COALESCE((old_doc ->> 'completed')::boolean, false) THEN
                            RAISE EXCEPTION 'Path C1 contract violation: completed erasure fence is immutable for %', actor_id
                                USING ERRCODE = 'P0001';
                        END IF;
                        RETURN NEW;
                    END IF;

                    SELECT value::jsonb INTO erasure_doc FROM public.state WHERE key = erasure_key;
                    IF erasure_doc IS NOT NULL AND COALESCE((erasure_doc ->> 'completed')::boolean, false) THEN
                        RAISE EXCEPTION 'Path C1 contract violation: post-erasure update prohibited for actor %', actor_id
                            USING ERRCODE = 'P0001';
                    END IF;
                END IF;

                IF is_event_key THEN
                    IF public.path_c1_barrier_enabled('write_once') THEN
                        RAISE EXCEPTION 'Path C1 conflict: persisted event key % is write-once', NEW.key
                            USING ERRCODE = '40001';
                    END IF;
                    RETURN NEW;
                END IF;

                IF is_metadata_key THEN
                    old_doc := OLD.value::jsonb;
                    new_doc := NEW.value::jsonb;
                    IF jsonb_typeof(new_doc) <> 'object' THEN
                        RAISE EXCEPTION 'Path C1 contract violation: metadata value must be a JSON object'
                            USING ERRCODE = 'P0001';
                    END IF;

                    old_erasure_pending := COALESCE((old_doc ->> 'sourceErasurePending')::boolean, false);
                    new_erasure_pending := COALESCE((new_doc ->> 'sourceErasurePending')::boolean, false);
                    old_seq_text := COALESCE(old_doc ->> 'currentSequence', '0');
                    old_seq := CASE WHEN old_seq_text ~ '^[0-9]+$' THEN old_seq_text::bigint ELSE 0 END;

                    IF public.path_c1_barrier_enabled('erasure_gate') THEN
                        IF old_erasure_pending AND NOT new_erasure_pending THEN
                            RAISE EXCEPTION 'Path C1 contract violation: cannot clear sourceErasurePending once set for %', actor_id
                                USING ERRCODE = 'P0001';
                        END IF;

                        IF new_erasure_pending THEN
                            new_seq_text := new_doc ->> 'currentSequence';
                            IF new_seq_text IS NULL OR new_seq_text !~ '^[0-9]+$' OR new_seq_text::bigint <> old_seq THEN
                                RAISE EXCEPTION 'Path C1 contract violation: cannot alter currentSequence while sourceErasurePending is true for %', actor_id
                                    USING ERRCODE = 'P0001';
                            END IF;

                            IF NOT old_erasure_pending THEN
                                SELECT value::jsonb INTO erasure_doc FROM public.state WHERE key = erasure_key;
                                IF erasure_doc IS NULL
                                    OR COALESCE((erasure_doc ->> 'completed')::boolean, false)
                                    OR COALESCE(erasure_doc ->> 'capabilityNonce', '') = '' THEN
                                    RAISE EXCEPTION 'Path C1 contract violation: forged sourceErasurePending without active erasure progress for %', actor_id
                                        USING ERRCODE = 'P0001';
                                END IF;
                            END IF;
                        END IF;
                    END IF;

                    IF public.path_c1_barrier_enabled('state_revision_cas') THEN
                        new_rev_text := new_doc ->> 'stateRevision';
                        IF NOT (new_doc ? 'stateRevision')
                            OR jsonb_typeof(new_doc -> 'stateRevision') <> 'number'
                            OR new_rev_text IS NULL
                            OR new_rev_text !~ '^[0-9]+$' THEN
                            RAISE EXCEPTION 'Path C1 contract violation: metadata update requires non-negative integer stateRevision'
                                USING ERRCODE = 'P0001';
                        END IF;

                        new_seq_text := new_doc ->> 'currentSequence';
                        IF NOT (new_doc ? 'currentSequence')
                            OR jsonb_typeof(new_doc -> 'currentSequence') <> 'number'
                            OR new_seq_text IS NULL
                            OR new_seq_text !~ '^[0-9]+$' THEN
                            RAISE EXCEPTION 'Path C1 contract violation: metadata update requires non-negative integer currentSequence'
                                USING ERRCODE = 'P0001';
                        END IF;

                        old_rev_text := COALESCE(old_doc ->> 'stateRevision', '0');
                        old_rev := CASE WHEN old_rev_text ~ '^[0-9]+$' THEN old_rev_text::bigint ELSE 0 END;
                        new_rev := new_rev_text::bigint;
                        new_seq := new_seq_text::bigint;

                        -- Evaluate revision CAS (retryable 40001) BEFORE currentSequence regression (permanent P0001)
                        -- so a stale actor losing a multi-event race receives a retryable conflict.
                        IF new_rev <> old_rev + 1 THEN
                            RAISE EXCEPTION 'Path C1 conflict: metadata stateRevision CAS mismatch (expected %, got %)', old_rev + 1, new_rev
                                USING ERRCODE = '40001';
                        END IF;

                        IF new_seq < old_seq THEN
                            RAISE EXCEPTION 'Path C1 contract violation: regressing currentSequence (% -> %) is prohibited', old_seq, new_seq
                                USING ERRCODE = 'P0001';
                        END IF;
                    END IF;
                END IF;

                RETURN NEW;
            END IF;

            IF TG_OP = 'DELETE' THEN
                IF public.path_c1_barrier_enabled('erasure_gate') THEN
                    IF is_event_key THEN
                        SELECT value::jsonb INTO meta_doc FROM public.state WHERE key = metadata_key;
                        SELECT value::jsonb INTO erasure_doc FROM public.state WHERE key = erasure_key;
                        IF meta_doc IS NULL
                            OR NOT COALESCE((meta_doc ->> 'sourceErasurePending')::boolean, false)
                            OR erasure_doc IS NULL
                            OR COALESCE((erasure_doc ->> 'completed')::boolean, false) THEN
                            RAISE EXCEPTION 'Path C1 contract violation: unauthorized delete of event key %', OLD.key
                                USING ERRCODE = 'P0001';
                        END IF;
                    ELSIF is_metadata_key THEN
                        old_doc := OLD.value::jsonb;
                        IF NOT COALESCE((old_doc ->> 'sourceErasurePending')::boolean, false) THEN
                            RAISE EXCEPTION 'Path C1 contract violation: unauthorized delete of metadata key %', OLD.key
                                USING ERRCODE = 'P0001';
                        END IF;
                    ELSIF OLD.key = erasure_key THEN
                        old_doc := OLD.value::jsonb;
                        IF COALESCE((old_doc ->> 'completed')::boolean, false) THEN
                            RAISE EXCEPTION 'Path C1 contract violation: cannot delete completed erasure fence %', OLD.key
                                USING ERRCODE = 'P0001';
                        END IF;
                    END IF;
                END IF;

                RETURN OLD;
            END IF;

            RETURN NEW;
        END;
        $$;

        DROP TRIGGER IF EXISTS trg_path_c1_enforce_actor_state ON public.state;
        CREATE TRIGGER trg_path_c1_enforce_actor_state
            BEFORE INSERT OR UPDATE OR DELETE ON public.state
            FOR EACH ROW
            EXECUTE FUNCTION public.path_c1_enforce_actor_state();

        -- Only effective row changes count. A BEFORE INSERT can become an UPDATE in a
        -- Dapr upsert. The metadata row serializes competing advances, including first use.
        CREATE TABLE IF NOT EXISTS public.path_c1_append_batch (
            transaction_id bigint NOT NULL,
            stream_key text NOT NULL,
            metadata_count integer NOT NULL,
            prior_head bigint,
            next_head bigint,
            event_count bigint NOT NULL,
            first_sequence bigint,
            last_sequence bigint,
            PRIMARY KEY (transaction_id, stream_key)
        );

        CREATE OR REPLACE FUNCTION public.path_c1_record_append()
        RETURNS trigger
        LANGUAGE plpgsql
        AS $$
        DECLARE
            actor_id text := split_part(NEW.key, '||', 3);
            stream text := split_part(NEW.key, '||', 1) || '||' || split_part(NEW.key, '||', 2)
                || '||' || actor_id || '||' || actor_id;
            event_prefix text := stream || ':events:';
            suffix text;
            position_number bigint;
            previous_head bigint;
            resulting_head bigint;
        BEGIN
            IF TG_OP = 'UPDATE' AND NEW.key IS DISTINCT FROM OLD.key THEN
                RAISE EXCEPTION 'Path C1 actor state key change prohibited' USING ERRCODE = 'P0001';
            END IF;
            IF actor_id = '' THEN RETURN NULL; END IF;

            IF NEW.key = stream || ':metadata' THEN
                previous_head := CASE WHEN TG_OP = 'INSERT' THEN 0 ELSE (OLD.value::jsonb ->> 'currentSequence')::bigint END;
                resulting_head := (NEW.value::jsonb ->> 'currentSequence')::bigint;
                IF previous_head IS NULL OR resulting_head IS NULL THEN
                    RAISE EXCEPTION 'Path C1 missing stream head' USING ERRCODE = 'P0001';
                END IF;
            ELSIF TG_OP = 'INSERT' AND starts_with(NEW.key, event_prefix) THEN
                suffix := substr(NEW.key, length(event_prefix) + 1);
                IF suffix !~ '^[1-9][0-9]{0,18}$' OR suffix::numeric > 9223372036854775807 THEN
                    RAISE EXCEPTION 'Path C1 invalid event position' USING ERRCODE = 'P0001';
                END IF;
                position_number := suffix::bigint;
            ELSE
                RETURN NULL;
            END IF;

            INSERT INTO public.path_c1_append_batch AS batch
                (transaction_id, stream_key, metadata_count, prior_head, next_head, event_count, first_sequence, last_sequence)
            VALUES (txid_current(), stream, CASE WHEN position_number IS NULL THEN 1 ELSE 0 END,
                previous_head, resulting_head, CASE WHEN position_number IS NULL THEN 0 ELSE 1 END,
                position_number, position_number)
            ON CONFLICT (transaction_id, stream_key) DO UPDATE SET
                metadata_count = batch.metadata_count + EXCLUDED.metadata_count,
                prior_head = COALESCE(batch.prior_head, EXCLUDED.prior_head),
                next_head = COALESCE(batch.next_head, EXCLUDED.next_head),
                event_count = batch.event_count + EXCLUDED.event_count,
                first_sequence = LEAST(batch.first_sequence, EXCLUDED.first_sequence),
                last_sequence = GREATEST(batch.last_sequence, EXCLUDED.last_sequence);
            RETURN NULL;
        END;
        $$;

        CREATE OR REPLACE FUNCTION public.path_c1_check_append()
        RETURNS trigger
        LANGUAGE plpgsql
        AS $$
        DECLARE
            batch public.path_c1_append_batch%ROWTYPE;
        BEGIN
            -- One deferred check per stream. The accumulator is removed in this transaction.
            DELETE FROM public.path_c1_append_batch
                WHERE transaction_id = NEW.transaction_id AND stream_key = NEW.stream_key
                RETURNING * INTO STRICT batch;

            -- Canonical positions are unique state keys. Count and endpoints therefore
            -- prove the full interval without scanning historical events. The independent
            -- revision barrier handles regressing heads and classifies stale writers first.
            IF batch.metadata_count <> 1
                OR batch.event_count <> GREATEST(batch.next_head - batch.prior_head, 0)
                OR (batch.event_count > 0 AND
                    (batch.first_sequence - 1 <> batch.prior_head OR batch.last_sequence <> batch.next_head))
            THEN
                RAISE EXCEPTION 'Path C1 append and metadata must advance together' USING ERRCODE = 'P0001';
            END IF;
            RETURN NULL;
        END;
        $$;

        DROP TRIGGER IF EXISTS trg_path_c1_record_append ON public.state;
        CREATE TRIGGER trg_path_c1_record_append
            AFTER INSERT OR UPDATE ON public.state
            FOR EACH ROW EXECUTE FUNCTION public.path_c1_record_append();

        DROP TRIGGER IF EXISTS trg_path_c1_check_append ON public.path_c1_append_batch;
        CREATE CONSTRAINT TRIGGER trg_path_c1_check_append
            AFTER INSERT ON public.path_c1_append_batch
            DEFERRABLE INITIALLY DEFERRED
            FOR EACH ROW EXECUTE FUNCTION public.path_c1_check_append();
        """;

    /// <summary>Returns the SQL statement toggling a single barrier for AC10 falsification.</summary>
    /// <param name="barrierName">One of the four defined barrier names.</param>
    /// <param name="enabled"><see langword="true"/> to enable; <see langword="false"/> to disable.</param>
    /// <returns>The SQL update statement.</returns>
    public static string SetBarrierSql(string barrierName, bool enabled)
    {
        if (barrierName is not (WriteOnceBarrier or StateRevisionCasBarrier or TtlRejectBarrier or ErasureGateBarrier))
        {
            throw new ArgumentOutOfRangeException(nameof(barrierName), barrierName, "Unknown Path C1 barrier.");
        }

        string value = enabled ? "true" : "false";
        return $"UPDATE public.path_c1_test_barriers SET enabled = {value} WHERE barrier_name = '{barrierName}';";
    }
}
