# EventStore architecture candidates

[The PostgreSQL state-store split](eventstore-postgresql-state-stores.yaml) is
the EventStore-owned logical declaration for Story 5.16. It records component
identities and scopes, the app settings that select the non-actor stores, and
the resiliency policy references for all three stores. The actor store is
selected by Dapr's actor flag and scope, so it has no app setting in
`bindings`. The component and resiliency path keys name inputs, not file paths.

The Server test harness compares the declaration with the module manifest's
gateway state bindings and the logical posture and state policy names from the
accepted Story 5.6 AppHost. The Tenants resiliency target is part of this
candidate. It is not present in the accepted AppHost resiliency file.

This file is not a Dapr resource or a deployment input. The [state-store
examples under `deploy/dapr`](../../../deploy/dapr) are legacy examples and do
not establish acceptance for the split. Story 5.7 owns production acceptance.
The declaration neither selects a Path C1 verifier nor establishes migration,
physical isolation, runtime parity, or production readiness. Invocation and
broker policy are outside this declaration and belong to Story 5.17.
