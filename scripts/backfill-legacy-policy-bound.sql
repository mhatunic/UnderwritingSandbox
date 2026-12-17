-- Run with psql -v policy_ids=1,2 -v legacy_region=EUROPE.
-- Use only policy IDs verified to lack PolicyBound in Kafka. Supply their confirmed region at Bind.
\set ON_ERROR_STOP on

BEGIN;

-- Serialize backfill runs so two operators cannot enqueue the same historical policy together.
SELECT pg_advisory_xact_lock(hashtext('underwriting:legacy-policy-bound-backfill'));

CREATE TEMP TABLE legacy_policy_candidates ON COMMIT DROP AS
SELECT requested.policy_id,
       policy."IssuedAt" AS issued_at,
       bind."Id" AS bind_request_id,
       quote."Id" AS quote_id,
       option."Id" AS option_id,
       option."Limit" AS bound_limit,
       submission."Id" AS submission_id,
       submission."ClassOfBusiness" AS class_of_business,
       btrim(:'legacy_region') AS region
FROM (SELECT DISTINCT unnest(string_to_array(:'policy_ids', ',')::integer[]) AS policy_id) AS requested
LEFT JOIN "Policies" AS policy ON policy."Id" = requested.policy_id
LEFT JOIN "BindRequests" AS bind ON bind."Id" = policy."BindRequestId" AND bind."Status" = 'Bound'
LEFT JOIN "QuoteOptions" AS option ON option."Id" = bind."QuoteOptionId"
LEFT JOIN "Quotes" AS quote ON quote."Id" = option."QuoteId"
LEFT JOIN "Submissions" AS submission ON submission."Id" = quote."SubmissionId";

DO $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM legacy_policy_candidates) OR EXISTS (
        SELECT 1 FROM legacy_policy_candidates
        WHERE submission_id IS NULL OR issued_at IS NULL OR bound_limit IS NULL OR bound_limit <= 0
            OR btrim(coalesce(class_of_business, '')) = '' OR region = ''
    ) THEN
        RAISE EXCEPTION 'Backfill requires valid issued policy IDs and a confirmed region';
    END IF;
END
$$;

WITH missing AS (
    SELECT candidate.*, gen_random_uuid() AS event_id
    FROM legacy_policy_candidates AS candidate
    WHERE NOT EXISTS (
        SELECT 1 FROM "UnderwritingOutboxMessages" AS existing
        WHERE existing."Payload"->>'eventType' = 'PolicyBound'
            AND existing."Payload"->'payload'->>'policyId' = candidate.policy_id::text
    )
    AND NOT EXISTS (
        SELECT 1 FROM "AuditEntries" AS existing
        WHERE existing."EventType" = 'PolicyBound'
            AND existing."Payload"->>'policyId' = candidate.policy_id::text
    )
)
INSERT INTO "UnderwritingOutboxMessages" ("EventId", "PartitionKey", "Payload", "OccurredAt")
SELECT event_id,
       submission_id::text,
       jsonb_build_object(
           'eventId', event_id,
           'eventType', 'PolicyBound',
           'version', 1,
           'submissionId', submission_id,
           'occurredAt', to_char(issued_at AT TIME ZONE 'UTC', 'YYYY-MM-DD"T"HH24:MI:SS.US"Z"'),
           'actorId', 'system:legacy-policy-backfill',
           'payload', jsonb_build_object(
               'policyId', policy_id,
               'bindRequestId', bind_request_id,
               'quoteId', quote_id,
               'quoteOptionId', option_id,
               'region', region,
               'classOfBusiness', class_of_business,
               'boundLimit', bound_limit
           )
       ),
       issued_at
FROM missing
ORDER BY issued_at, policy_id
RETURNING "Payload"->'payload'->>'policyId' AS policy_id, "EventId";

COMMIT;
