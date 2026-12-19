# Least-privilege OpenBao HCL policy for app ID: eventstore-admin-ui (AD-24, Story 7.6)
# Derived strictly from deploy/dapr/openbao-secret-contract.yaml.
# Read-only exact path for Admin.UI OIDC client credential only.

path "secret/data/dapr/eventstore-admin-ui/oidc-client" {
  capabilities = ["read"]
}
