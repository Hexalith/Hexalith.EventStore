using System.Text.Json;

using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Effects;
using Hexalith.EventStore.DomainService;

namespace Hexalith.EventStore.Server.LiveSidecar.Tests.Fixtures;

/// <summary>
/// Wire fixtures from Works 7aa1c2aa, RegistryEffectEvidence.Translate and WorksCatalogAdapters.
/// The seventh payload is CommandGolden/RecordChildConflict.v1.json with the original and changed digests.
/// These fixed examples exercise SDK encoding and admission without installing a Works runtime.
/// </summary>
internal sealed record RegistryContractVector(
    string CommandType,
    string Purpose,
    string OperationId,
    EffectIdentity Identity,
    string MessageId,
    string SemanticDigest,
    string PayloadDigest,
    string Payload) : IIdempotencyIntentAdapter
{
    /// <inheritdoc/>
    public string AdapterId => $"hexalith:{OperationId}:intent-v1";

    /// <inheritdoc/>
    public int DescriptorVersion => 1;

    /// <inheritdoc/>
    public IdempotencyReplayRetentionTier RetentionTier => IdempotencyReplayRetentionTier.Mutation;

    /// <inheritdoc/>
    public IdempotencyCanonicalIntent CreateIntent(IdempotencyIntentCommand command)
        => new($"{command.Tenant}:{command.Domain}:{command.AggregateId}",
            JsonSerializer.SerializeToUtf8Bytes(new Dictionary<string, string>
            {
                ["payload-sha256"] = CanonicalIntentPayload.Sha256CanonicalJson(command.Payload),
            }), null, OperationId + ":local-policy-v1", null, null);

    /// <summary>One primary occurrence per Registry leg, including a refusal with both request digests.</summary>
    internal static IReadOnlyList<RegistryContractVector> All { get; } =
    [
        new("AdmitChild", "works.registry-admit", "work:admit-child",
            new("tenant-alpha", "work-tree", "registry", 1, "works.registry.v1", "work", "work-001", 0),
            "wrk-THCZ5XFV7ZYVYRYNN84WAZNZV44SG51T98PWB8E0GZNWCYMM7QTG",
            "BY6146JKMWDRX097CJR209X3NYPV8X7PCWH36YRGCMRE9WGFZZ7G",
            "730AE4QM8A99HJBZFZ0DY1CJYWTKGT5NG18H2AK4KS8W902Y6FK0",
            """{"RequestId":"request-1","Request":{"TenantId":{"Value":"tenant-alpha"},"Parent":{"Value":"work-001"},"Child":{"Value":"child-001"},"Obligation":{"Description":"  Plan child  ","Reference":{"Value":"expectation-ref-001"}},"Estimated":null,"Unit":null,"Schedule":{"Priority":"High","DueDate":"2026-07-15"},"ExecutorBinding":{"PartyId":{"Value":"party-123"},"Channel":"Mcp","AuthorityLevel":"Coordinate"},"ConversationCorrelationId":{"Value":"conversation-456"},"SuspendParentUntilChildCompletes":true}}"""),
        new("ReserveWorkTreeEdge", "works.registry-reserve", "work-tree:reserve-work-tree-edge",
            new("tenant-alpha", "work", "work-001", 2, "works.registry.v1", "work-tree", "registry", 0),
            "wrk-7TMYTASN38A48NVK6AZVJ78ZFP623NVJZ9WGDK3KH647SC1T7PE0",
            "KWNXB8063DCB15XH1AHKNX0ATVJXBNSM5K2E4GSNXYR0WGCH3W00",
            "QRCXMGZZRW2C8SBTRC6F7YEKKGCCPYWR8J948Z7F34J5AYYZRDP0",
            """{"Admission":{"RequestId":"request-1","Request":{"TenantId":{"Value":"tenant-alpha"},"Parent":{"Value":"work-001"},"Child":{"Value":"child-001"},"Obligation":{"Description":"  Plan child  ","Reference":{"Value":"expectation-ref-001"}},"Estimated":null,"Unit":null,"Schedule":{"Priority":"High","DueDate":"2026-07-15"},"ExecutorBinding":{"PartyId":{"Value":"party-123"},"Channel":"Mcp","AuthorityLevel":"Coordinate"},"ConversationCorrelationId":{"Value":"conversation-456"},"SuspendParentUntilChildCompletes":true},"ResolvedUnit":{"Value":"point"},"Digest":"WK9KXJVVV3YRJ2KTX9N73QGYNQG3QDPPZ3FNE6BHD9VKRDD31YTG"},"ParentAdmissionSequence":2}"""),
        new("AuthorizeChildCreation", "works.registry-authorize", "work-tree:authorize-child-creation",
            new("tenant-alpha", "work-tree", "registry", 2, "works.registry.v1", "work-tree", "registry", 0),
            "wrk-FVPJZ0G6GMCMG6C1CBEFV240J22JS650NJM9P3N5Q0099SQRRJYG",
            "ZP4YFNN2HJP989P7JV48N7053H8SRWWB4JE0T2491BHFTFM5KNGG",
            "Z5ASG5TZ2KC9A4C89Y2QHHX6A6H028200Q4VGA6R92RFXP9P1BW0",
            """{"Admission":{"RequestId":"request-1","Request":{"TenantId":{"Value":"tenant-alpha"},"Parent":{"Value":"work-001"},"Child":{"Value":"child-001"},"Obligation":{"Description":"  Plan child  ","Reference":{"Value":"expectation-ref-001"}},"Estimated":null,"Unit":null,"Schedule":{"Priority":"High","DueDate":"2026-07-15"},"ExecutorBinding":{"PartyId":{"Value":"party-123"},"Channel":"Mcp","AuthorityLevel":"Coordinate"},"ConversationCorrelationId":{"Value":"conversation-456"},"SuspendParentUntilChildCompletes":true},"ResolvedUnit":{"Value":"point"},"Digest":"WK9KXJVVV3YRJ2KTX9N73QGYNQG3QDPPZ3FNE6BHD9VKRDD31YTG"},"ReservationSequence":2}"""),
        new("CreateWorkItem", "works.registry-child-create", "work:create-work-item",
            new("tenant-alpha", "work-tree", "registry", 3, "works.registry.v1", "work", "child-001", 0),
            "wrk-TY1EE02Z4DYP1SN03VEPTFERC02GFBKF2CPKYE57TCG48P4XJDC0",
            "ZFA64FR9CJ21CG61Z8VF59DVYQZZCBNA8HRFG8FDGJS296PR4P0G",
            "1EZYBWC0WSV3SYQ7T34P9WDYA4MDP7G1RKR5A4PKAY09FRGNYREG",
            """{"TenantId":{"Value":"tenant-alpha"},"WorkItemId":{"Value":"child-001"},"Obligation":"  Plan child  ","InitialEffort":null,"Schedule":{"Priority":"High","DueDate":"2026-07-15"},"Parent":{"TenantId":{"Value":"tenant-alpha"},"WorkItemId":{"Value":"work-001"}},"ExecutorBinding":{"PartyId":{"Value":"party-123"},"Channel":"Mcp","AuthorityLevel":"Coordinate"},"ConversationCorrelationId":{"Value":"conversation-456"},"ProposedParentAncestors":null,"ProposedParentDepth":1,"MaxDepth":32,"Authorization":{"Admission":{"RequestId":"request-1","Request":{"TenantId":{"Value":"tenant-alpha"},"Parent":{"Value":"work-001"},"Child":{"Value":"child-001"},"Obligation":{"Description":"  Plan child  ","Reference":{"Value":"expectation-ref-001"}},"Estimated":null,"Unit":null,"Schedule":{"Priority":"High","DueDate":"2026-07-15"},"ExecutorBinding":{"PartyId":{"Value":"party-123"},"Channel":"Mcp","AuthorityLevel":"Coordinate"},"ConversationCorrelationId":{"Value":"conversation-456"},"SuspendParentUntilChildCompletes":true},"ResolvedUnit":{"Value":"point"},"Digest":"WK9KXJVVV3YRJ2KTX9N73QGYNQG3QDPPZ3FNE6BHD9VKRDD31YTG"},"ReservationId":"reservation-1","FencingToken":1}}"""),
        new("AttachWorkTreeEdge", "works.registry-attach", "work-tree:attach-work-tree-edge",
            new("tenant-alpha", "work", "child-001", 1, "works.registry.v1", "work-tree", "registry", 0),
            "wrk-TV8JSAN81QPET1GR5WHRN641DPTSS709ZQH2GJ6V52AM2VPH5RNG",
            "7JQM3WH85Y2V6JF8W34XQG2XT97B80QRPHJTX8QED3EAASWP6QN0",
            "B7XDD8RXHV58Q5Z4RFGF058H1HX2S3KEPKYXZ8FWQ4QJA0617GAG",
            """{"Authorization":{"Admission":{"RequestId":"request-1","Request":{"TenantId":{"Value":"tenant-alpha"},"Parent":{"Value":"work-001"},"Child":{"Value":"child-001"},"Obligation":{"Description":"  Plan child  ","Reference":{"Value":"expectation-ref-001"}},"Estimated":null,"Unit":null,"Schedule":{"Priority":"High","DueDate":"2026-07-15"},"ExecutorBinding":{"PartyId":{"Value":"party-123"},"Channel":"Mcp","AuthorityLevel":"Coordinate"},"ConversationCorrelationId":{"Value":"conversation-456"},"SuspendParentUntilChildCompletes":true},"ResolvedUnit":{"Value":"point"},"Digest":"WK9KXJVVV3YRJ2KTX9N73QGYNQG3QDPPZ3FNE6BHD9VKRDD31YTG"},"ReservationId":"reservation-1","FencingToken":1},"ChildCreationSequence":1}"""),
        new("SpawnChild", "works.registry-bookkeeping", "work:spawn-child",
            new("tenant-alpha", "work-tree", "registry", 4, "works.registry.v1", "work", "work-001", 0),
            "wrk-N1S8J8678M5Z45EVBKS8Y9XZDKCBAW93YCXRYTMA7CQPD5TQNCR0",
            "V094Z3641JR664M0YP47Y0F3S7DSGK2ZZ317GBWSQ2WA0V0C8A0G",
            "ZFRSKF2M5QFR0EP2ZT0SRTTE8G520D92RD7JZ8Q1Q4WW265Y2HWG",
            """{"TenantId":{"Value":"tenant-alpha"},"WorkItemId":{"Value":"work-001"},"ChildWorkItemId":{"Value":"child-001"},"Obligation":"  Plan child  ","InitialEffort":null,"Schedule":{"Priority":"High","DueDate":"2026-07-15"},"ExecutorBinding":{"PartyId":{"Value":"party-123"},"Channel":"Mcp","AuthorityLevel":"Coordinate"},"ConversationCorrelationId":{"Value":"conversation-456"},"SuspendParentUntilChildCompletes":true,"ProposedParentAncestors":null,"ProposedParentDepth":1,"MaxDepth":32,"ExistingChildParent":null,"Authorization":{"Admission":{"RequestId":"request-1","Request":{"TenantId":{"Value":"tenant-alpha"},"Parent":{"Value":"work-001"},"Child":{"Value":"child-001"},"Obligation":{"Description":"  Plan child  ","Reference":{"Value":"expectation-ref-001"}},"Estimated":null,"Unit":null,"Schedule":{"Priority":"High","DueDate":"2026-07-15"},"ExecutorBinding":{"PartyId":{"Value":"party-123"},"Channel":"Mcp","AuthorityLevel":"Coordinate"},"ConversationCorrelationId":{"Value":"conversation-456"},"SuspendParentUntilChildCompletes":true},"ResolvedUnit":{"Value":"point"},"Digest":"WK9KXJVVV3YRJ2KTX9N73QGYNQG3QDPPZ3FNE6BHD9VKRDD31YTG"},"ReservationId":"reservation-1","FencingToken":1}}"""),
        new("RecordChildConflict", "works.registry-conflict", "work:record-child-conflict",
            new("tenant-alpha", "work-tree", "registry", 5, "works.registry.v1", "work", "work-001", 0),
            "wrk-NDGPGQQ9Z5W8AGXCVSH1JNYE6FJH537RYCWQRB7Y2NVDNGKJ6GC0",
            "V49WF1990GXEVHSNAY96QBPHZZW7FPQ2EFKP2VK8MAEEBRXWZ4KG",
            "7A2YJY8KEHCBQZ9JMT7GZGAPVVA8GQYSMGXXF7ZNBJFJ8PZP3GDG",
            """{"TenantId":{"Value":"tenant-alpha"},"WorkItemId":{"Value":"work-001"},"RequestId":"request-1","OriginalDigest":"MQVXJSMTZ90YQ6XCB8TXYHEG48TADZ2ZGNRP6GQFCD8242W8XY4G","ConflictingDigest":"65Z91J0CDSC7C2F92EB8QKYX2R630CXTVET557PF1W4RAMXEVHZG"}"""),
    ];
}
