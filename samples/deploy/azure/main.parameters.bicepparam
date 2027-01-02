// Azure Container Apps Deployment — Reference Parameters (Digest-Bound)
// =====================================================================
// Customize these parameters for your Aspire-generated Bicep output.
// Production deployments require immutable OCI image-index digests
// (`repository@sha256:<64 lowercase hex>`) verified against a canonical
// ReleaseIdentity via `python3 deploy/images.py check aca --evidence-dir /path/to/release-evidence --params ...`.
// Never use `latest`, `staging-latest`, SemVer-only tags, unvalidated SHA tags,
// or rejected `v3.94.1` in production.
//
// See docs/guides/deployment-azure-container-apps.md and
// docs/operations/immutable-production-images.md for the full walkthrough.
//
// Usage:
//   az deployment group create \
//     --resource-group <your-rg> \
//     --template-file ./publish-output/azure/main.bicep \
//     --parameters ./samples/deploy/azure/main.parameters.bicepparam

using '../../../publish-output/azure/main.bicep'

// Resource group and location
param location = 'eastus'

// Production EventStore gateway image: replace with the exact validated OCI index digest
// recorded by the canonical ReleaseIdentity (validate with `deploy/images.py`).
param eventstore_containerimage = 'registry.hexalith.com/eventstore@sha256:<validated-release-identity-index-digest>'

// Container Apps Environment name
param environmentName = 'hexalith-env'

// Azure Container Registry name (must be globally unique)
param acrName = 'hexalithacr'
