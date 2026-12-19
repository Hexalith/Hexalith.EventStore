# Least-privilege OpenBao HCL policy for app ID: sample (AD-24, Story 7.6)
# Derived strictly from deploy/dapr/openbao-secret-contract.yaml.
# Verification-only public keys (never issuer signing private keys) plus sample OIDC workload client.

path "secret/data/dapr/shared/actor-context-verification-keys" {
  capabilities = ["read"]
}

path "secret/data/dapr/shared/gateway-proof-verification-keys" {
  capabilities = ["read"]
}

path "secret/data/dapr/sample/oidc-workload-client" {
  capabilities = ["read"]
}
