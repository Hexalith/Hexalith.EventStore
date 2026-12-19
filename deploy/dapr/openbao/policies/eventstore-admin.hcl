# Least-privilege OpenBao HCL policy for app ID: eventstore-admin (AD-24, Story 7.6)
# Derived strictly from deploy/dapr/openbao-secret-contract.yaml.
# Read-only exact paths only; zero access to EventStore signing private keys or OIDC client secrets.

path "secret/data/dapr/eventstore/statestore-postgresql" {
  capabilities = ["read"]
}

path "secret/data/dapr/eventstore/statestore-cosmosdb" {
  capabilities = ["read"]
}
