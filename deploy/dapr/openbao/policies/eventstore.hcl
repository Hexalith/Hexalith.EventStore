# Least-privilege OpenBao HCL policy for app ID: eventstore (AD-24, Story 7.6)
# Derived strictly from deploy/dapr/openbao-secret-contract.yaml.
# Read-only exact paths only; no wildcards, no write/delete/list capabilities.

path "secret/data/dapr/eventstore/statestore-postgresql" {
  capabilities = ["read"]
}

path "secret/data/dapr/eventstore/statestore-cosmosdb" {
  capabilities = ["read"]
}

path "secret/data/dapr/eventstore/pubsub-kafka" {
  capabilities = ["read"]
}

path "secret/data/dapr/eventstore/pubsub-rabbitmq" {
  capabilities = ["read"]
}

path "secret/data/dapr/eventstore/pubsub-servicebus" {
  capabilities = ["read"]
}

path "secret/data/dapr/eventstore/idempotency-digest-keys" {
  capabilities = ["read"]
}

path "secret/data/dapr/eventstore/actor-context-signing-key" {
  capabilities = ["read"]
}

path "secret/data/dapr/shared/actor-context-verification-keys" {
  capabilities = ["read"]
}

path "secret/data/dapr/eventstore/gateway-proof-signing-key" {
  capabilities = ["read"]
}

path "secret/data/dapr/shared/gateway-proof-verification-keys" {
  capabilities = ["read"]
}

path "secret/data/dapr/eventstore/oidc-workload-client" {
  capabilities = ["read"]
}
