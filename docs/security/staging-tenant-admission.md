# Staging tenant admission

This local gateway contract supports one direct service flow. It requires the public JWT scheme, an enrolled native command source and a trusted realm observer. No HTTP endpoint installs grants. The policy cannot establish that an observer or a deployed release is trusted.

## Host configuration

Supply the following values from the verified realm and owner declaration under `EventStore:RealmAdmission`. A missing section leaves existing human authentication unchanged and refuses synthetic credentials. A configured section requires current group membership for humans and synthetic clients alike.

| Field | Accepted value |
| --- | --- |
| `platform.realmContractVersion` | `hexalith.realm-contract.v1` |
| `Issuer` | Canonical HTTPS realm issuer, matching the validated token. The enabled flow requires a staging realm under `/realms/`. |
| `syntheticTenantId` | One canonical fixed tenant, distinct from the run target. |
| `MaximumAgeSeconds` | Positive integer supplied by the deployment. The observer must be strictly fresher than this limit. No default. |
| `platform.stagingTenantLifecycle` | Only in the Staging host. Omit to disable. The string `true` enables the exception and `false` disables it. Even a disabled clause is invalid in Production. |
| `Flow`, `Surface`, `Operations` | When enabled, exactly `tenant-run-lifecycle`, `tenant-api`, `create-run-tenant,get-tenant,disable-run-tenant` in that order. |
| `RunId` | A canonical run identifier. The only possible target is `run-<RunId>`, itself a canonical tenant. |

The generated Tenants host needs the same binding to forward a run detail read. It forwards the bearer for a second decision at the gateway. Enroll the two commands as public, service-only operations and the read as the existing tenant detail query. Only an authenticated bearer for `hexalith-eventstore` with one subject, issuer, authorized client and surface is eligible. A conflicting client, workload or delegated actor is refused. Ordinary users require `hexalith-admission`. Synthetic clients require `synthetic-<surface>`, the single string claim `eventstore:synthetic` equal to `true`, an explicit permission, only the fixed tenant grant, no global administration and current `hexalith-synthetic-admission` membership. The direct lifecycle additionally requires `synthetic-service` and only the applicable permissions below.

| Operation | Scope | Permission | Evidence |
| --- | --- | --- | --- |
| `create-run-tenant` | `platform:tenants` | `tenants:create-run` | Empty source, exact target, boolean `isSynthetic: true`. |
| `get-tenant` | Run tenant | `get-tenant` | Same actor and origin, exact creation batch, normal query authorization and Tenants reader membership. |
| `disable-run-tenant` | `platform:tenants` | `tenants:cleanup-run` | Same actor and origin, exact creation batch. No marker in the cleanup request. |

## Authority and failure handling

Register a trusted `IRealmAdmissionSource` adapter in the gateway host. The hosted monitor opens the subscription for the configured issuer, rebuilds `RealmAdmissionProjection` from the live snapshot and applies each contiguous admin event. A foreign issuer, stream failure or disconnect invalidates membership. Without a source the projection starts empty. A heartbeat advances the cursor only after verifying the authority is caught up. Use `Invalidate` immediately on any loss of authority and before restore. Missing, stale, future or gapped input denies admission. Rebuilds and re-grants rotate the grant identifier. Process restart begins empty. Never rebuild from restored membership alone.

The actor requires an exact `ICompleteCommandSourceAuthority` enrollment for `system:tenants:run-<RunId>`. Tenants verifies the workload-bound command and native prefix with the SDK. The actor rechecks the initiating grant before processing and immediately before saving. Only the verified origin is added to the native creation envelope after checking the returned tenant, marker and creator. Its native source proof covers the origin, actor and event. A later head other than the two original events closes the exception, even during projection lag.

This implementation requires the gateway and actor to share the same live projection instance. A separate process cannot reuse that instance's grant. No remote observer, cross-replica delivery, chained actor or asynchronous cross-module flow is qualified here. Keep such paths disabled. A successful command submission alone does not establish a committed creation or cleanup.
