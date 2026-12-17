using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

using Hexalith.EventStore.Client.Effects;
using Hexalith.EventStore.Client.Gateway;
using Hexalith.EventStore.Client.Processes;
using Hexalith.EventStore.Contracts.Effects;
using Hexalith.EventStore.Contracts.Processes;
using Hexalith.EventStore.Contracts.Streams;

using Microsoft.Extensions.Options;

namespace Hexalith.EventStore.DomainService;

/// <summary>Processes bounded source pages under a durable source fence and target effect receipts.</summary>
public sealed class CheckpointedProcessRunner(
    IEventStoreGatewayClient gateway,
    IProcessTranslator translator,
    IProcessDelegationProvider delegation,
    ITrustedEffectSubmitter submitter,
    ProcessCheckpointStore checkpoints,
    IOptions<EventStoreProcessOptions> options,
    TimeProvider? time = null)
{
    private readonly IEventStoreGatewayClient _gateway = gateway ?? throw new ArgumentNullException(nameof(gateway));
    private readonly IProcessTranslator _translator = translator ?? throw new ArgumentNullException(nameof(translator));
    private readonly IProcessDelegationProvider _delegation = delegation ?? throw new ArgumentNullException(nameof(delegation));
    private readonly ITrustedEffectSubmitter _submitter = submitter ?? throw new ArgumentNullException(nameof(submitter));
    private readonly ProcessCheckpointStore _checkpoints = checkpoints ?? throw new ArgumentNullException(nameof(checkpoints));
    private readonly EventStoreProcessOptions _options = (options ?? throw new ArgumentNullException(nameof(options))).Value;
    private readonly TimeProvider _time = time ?? TimeProvider.System;

    /// <summary>Runs at most one source page; a full page remains Incomplete for the next pass.</summary>
    public Task<ProcessRunResult> RunAsync(ProcessSource source, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        return RunWithSweepAsync(source, null, cancellationToken);
    }

    /// <summary>Runs a source within a currently owned recovery pass.</summary>
    internal async Task<ProcessRunResult> RunWithSweepAsync(ProcessSource source, ProcessSweepState? sweepOwner, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(source);
        source.Validate();
        if (!await _checkpoints.EnsureCandidateAsync(source, sweepOwner, cancellationToken).ConfigureAwait(false))
        {
            ProcessSourceState pending = await WithDeadline(ct => _checkpoints.GetAsync(source, ct), cancellationToken).ConfigureAwait(false);
            return new ProcessRunResult(pending.Checkpoint, ProcessSourceStatus.Incomplete, 0, "candidate-publication");
        }
        ProcessPendingTransition? priorHandoff = sweepOwner is { PendingTransitions.Count: > 0 }
            ? sweepOwner.PendingTransitions.GetValueOrDefault(ProcessStateKeys.SourceId(source))
            : null;
        ProcessSourceState? owned = await WithDeadline(ct => _checkpoints.AcquireAsync(source, priorHandoff, ct), cancellationToken).ConfigureAwait(false);
        if (owned is null)
        {
            // A release can occur between failed acquisition and inspection. No unprocessed source is resolved.
            ProcessSourceState current = await WithDeadline(ct => _checkpoints.GetAsync(source, ct), cancellationToken).ConfigureAwait(false);
            return new ProcessRunResult(current.Checkpoint,
                current.Status == ProcessSourceStatus.Active ? ProcessSourceStatus.Incomplete : current.Status,
                0,
                current.ReasonCode ?? "source-busy");
        }

        try
        {
            if (owned.Status is ProcessSourceStatus.Parked or ProcessSourceStatus.Quarantined)
            {
                return Result(owned, 0);
            }

            if (owned.Attempts >= _options.RetryLimit)
            {
                owned = await FailAsync(owned, owned.ReasonCode ?? "retry-exhausted", owned.FailureSequence, false, sweepOwner, cancellationToken).ConfigureAwait(false);
                return Result(owned, 0);
            }

            StreamReadRequest request = new(source.Tenant, source.Domain, source.Aggregate, owned.Checkpoint,
                PageSize: Math.Min(Math.Min(Math.Min(_options.PageSize, _options.MaxEnvelopesPerRun),
                    Math.Max(1, _options.MaxPageBytes / _options.MaxEventBytes)),
                    Math.Max(1, _options.MaxCommandBytesPerPage / _options.MaxCommandBytesPerEnvelope)));
            StreamReadPage page;
            try
            {
                page = await WithReadDeadline(ct => _gateway.ReadWorkloadStreamAsync(request, ct), cancellationToken).ConfigureAwait(false);
            }
            catch (ProcessReadAdmissionException)
            {
                owned = await RecordReadPressureAsync(owned, owned.FailureSequence, sweepOwner, cancellationToken).ConfigureAwait(false);
                return Result(owned, 0);
            }
            catch (Exception exception) when (IsOperational(exception, cancellationToken))
            {
                bool corrupt = exception is JsonException || exception is EventStoreGatewayException gatewayException
                    && (gatewayException.ReasonCode is StreamReplayReasonCodes.MissingEvent or StreamReplayReasonCodes.CorruptEvent
                        || gatewayException.Code is StreamReplayReasonCodes.MissingEvent or StreamReplayReasonCodes.CorruptEvent);
                string reason = corrupt ? "invalid-evidence" : "source-read";
                owned = await FailAsync(owned, reason, corrupt ? null : owned.FailureSequence, corrupt, sweepOwner, cancellationToken).ConfigureAwait(false);
                return Result(owned, 0);
            }

            try
            {
                ValidatePage(request, page);
            }
            catch (Exception exception) when (IsOperational(exception, cancellationToken))
            {
                owned = await FailAsync(owned, "invalid-evidence", null, true, sweepOwner, cancellationToken).ConfigureAwait(false);
                return Result(owned, 0);
            }

            if (page.Events.Count == 0)
            {
                if (owned.PendingPlan is not null || owned.FailureSequence is { } failedSequence && failedSequence > owned.Checkpoint)
                {
                    owned = await FailAsync(owned, "invalid-evidence", owned.PendingPlan?.Sequence ?? owned.FailureSequence, true, sweepOwner, cancellationToken).ConfigureAwait(false);
                    return Result(owned, 0);
                }
                owned = await WithDeadline(ct => _checkpoints.UpdateOwnedAsync(owned, state => state with
                {
                    Status = ProcessSourceStatus.Active,
                    Attempts = 0,
                    ReasonCode = null,
                    FailureSequence = null,
                }, ct, sweepOwner), cancellationToken).ConfigureAwait(false);
                return Result(owned, 0);
            }

            // A validated head clears failures from an earlier read or envelope. A
            // replay of the same failed envelope keeps its retry budget intact.
            bool newEvidence = owned.FailureSequence != page.Events[0].SequenceNumber;
            owned = await WithDeadline(ct => _checkpoints.UpdateOwnedAsync(owned, state => state with
            {
                Status = ProcessSourceStatus.Incomplete,
                Attempts = newEvidence ? 0 : state.Attempts,
                ReasonCode = null,
                FailureSequence = newEvidence ? null : state.FailureSequence,
            }, ct, sweepOwner), cancellationToken).ConfigureAwait(false);

            int processed = 0;
            int pageCommandBytes = 0;
            long serviceStarted = _time.GetTimestamp();
            foreach (StreamReadEvent streamEvent in page.Events)
            {
                if (processed > 0 && _time.GetElapsedTime(serviceStarted) >= _options.SourceServiceQuantum)
                {
                    return Result(owned, processed);
                }

                owned = await WithDeadline(ct => _checkpoints.RenewAsync(owned, ct), cancellationToken).ConfigureAwait(false);
                IReadOnlyList<ProcessEffect> effects;
                try
                {
                    if (owned.PendingPlan is { } retained)
                    {
                        effects = CaptureEffects(source, streamEvent, retained.Effects, cancellationToken);
                        if (retained.Sequence != streamEvent.SequenceNumber || retained.EvidenceDigest != EvidenceDigest(streamEvent, effects))
                            throw new InvalidOperationException("Retained process plan differs from committed source evidence.");
                    }
                    else
                    {
                        effects = await CaptureEnvelopeAsync(source, streamEvent, cancellationToken).ConfigureAwait(false);
                    }

                    if (_submitter is HttpTrustedEffectSubmitter)
                    {
                        foreach (ProcessEffect effect in effects)
                        {
                            HttpTrustedEffectSubmitter.EnsureMinimumBodyFits(
                                CreateSubmission(source, streamEvent.SequenceNumber, effect), streamEvent.MessageId);
                        }
                    }
                }
                catch (ProcessReadAdmissionException)
                {
                    owned = await RecordReadPressureAsync(owned, streamEvent.SequenceNumber, sweepOwner, cancellationToken).ConfigureAwait(false);
                    return Result(owned, processed);
                }
                catch (ProcessEvidenceUnavailableException)
                {
                    owned = await FailAsync(owned, "evidence-unavailable", streamEvent.SequenceNumber, false, sweepOwner, cancellationToken).ConfigureAwait(false);
                    return Result(owned, processed);
                }
                catch (HttpRequestException exception) when (HttpTrustedEffectSubmitter.IsLocalBodySizeRefusal(exception))
                {
                    owned = await FailAsync(owned, "effect-request-too-large", streamEvent.SequenceNumber, true, sweepOwner, cancellationToken).ConfigureAwait(false);
                    return Result(owned, processed);
                }
                catch (Exception exception) when (exception is TimeoutException || exception is OperationCanceledException && !cancellationToken.IsCancellationRequested)
                {
                    owned = await FailAsync(owned, "translation-timeout", streamEvent.SequenceNumber, false, sweepOwner, cancellationToken).ConfigureAwait(false);
                    return Result(owned, processed);
                }
                catch (Exception exception) when (IsOperational(exception, cancellationToken))
                {
                    owned = await FailAsync(owned, "invalid-evidence", streamEvent.SequenceNumber, true, sweepOwner, cancellationToken).ConfigureAwait(false);
                    return Result(owned, processed);
                }

                try
                {
                    pageCommandBytes = checked(pageCommandBytes + effects.Sum(static effect => checked(effect.CommandPayload.Length + Encoding.UTF8.GetByteCount(effect.CommandType))));
                    if (pageCommandBytes > _options.MaxCommandBytesPerPage)
                        throw new InvalidOperationException("Process translation exceeds page command byte limit.");
                }
                catch (Exception exception) when (exception is OverflowException or InvalidOperationException)
                {
                    owned = await FailAsync(owned, "invalid-evidence", streamEvent.SequenceNumber, true, sweepOwner, cancellationToken).ConfigureAwait(false);
                    return Result(owned, processed);
                }

                if (owned.PendingPlan is null)
                {
                    try
                    {
                        // SDK-owned original plan survives mutable target state, including a no-op
                        // receipt with no event. No target submission can precede this durable CAS.
                        owned = await WithDeadline(ct => _checkpoints.UpdateOwnedAsync(owned, state => state with
                        {
                            PendingPlan = new ProcessEnvelopePlan(streamEvent.SequenceNumber, EvidenceDigest(streamEvent, effects), effects),
                        }, ct, sweepOwner), cancellationToken).ConfigureAwait(false);
                    }
                    catch (ProcessReadAdmissionException)
                    {
                        owned = await RecordReadPressureAsync(owned, streamEvent.SequenceNumber, sweepOwner, cancellationToken).ConfigureAwait(false);
                        return Result(owned, processed);
                    }
                    catch (Exception exception) when (IsOperational(exception, cancellationToken))
                    {
                        owned = await FailAsync(owned, "plan-unavailable", streamEvent.SequenceNumber, false, sweepOwner, cancellationToken).ConfigureAwait(false);
                        return Result(owned, processed);
                    }
                }

                foreach (ProcessEffect effect in effects)
                {
                    owned = await WithDeadline(ct => _checkpoints.RenewAsync(owned, ct), cancellationToken).ConfigureAwait(false);
                    TrustedEffectSubmission submission = CreateSubmission(source, streamEvent.SequenceNumber, effect);
                    TrustedEffectContext context;
                    try
                    {
                        context = await WithEffectDeadline(ct => _delegation.CreateAsync(submission, streamEvent.MessageId, ct), cancellationToken).ConfigureAwait(false);
                    }
                    catch (ProcessReadAdmissionException)
                    {
                        owned = await RecordReadPressureAsync(owned, streamEvent.SequenceNumber, sweepOwner, cancellationToken).ConfigureAwait(false);
                        return Result(owned, processed);
                    }
                    catch (Exception exception) when (IsOperational(exception, cancellationToken))
                    {
                        owned = await FailAsync(owned, "delegation-unavailable", streamEvent.SequenceNumber, false, sweepOwner, cancellationToken).ConfigureAwait(false);
                        return Result(owned, processed);
                    }

                    if (context is null || !string.Equals(context.CausationId, streamEvent.MessageId, StringComparison.Ordinal))
                    {
                        owned = await FailAsync(owned, "delegation-unavailable", streamEvent.SequenceNumber, false, sweepOwner, cancellationToken).ConfigureAwait(false);
                        return Result(owned, processed);
                    }

                    try
                    {
                        // Delegation may consume almost the whole operation deadline. Fence the
                        // source again immediately before handing the effect to the target.
                        owned = await WithDeadline(ct => _checkpoints.RenewAsync(owned, ct), cancellationToken).ConfigureAwait(false);
                        TrustedEffectResult? receipt = await WithEffectDeadline(ct => _submitter.SubmitAsync(submission, context, ct), cancellationToken).ConfigureAwait(false);
                        if (receipt is null || receipt.EffectId != EffectIdentityCodec.ComputeEffectId(submission.Identity)
                            || !Enum.IsDefined(receipt.Disposition))
                        {
                            owned = await FailAsync(owned, "invalid-receipt", streamEvent.SequenceNumber, true, sweepOwner, cancellationToken).ConfigureAwait(false);
                            return Result(owned, processed);
                        }

                        if (receipt.Disposition is TrustedEffectDisposition.Conflict or TrustedEffectDisposition.Unavailable)
                        {
                            bool conflict = receipt.Disposition == TrustedEffectDisposition.Conflict;
                            owned = await FailAsync(owned, conflict ? "effect-conflict" : "effect-unknown",
                                streamEvent.SequenceNumber, conflict, sweepOwner, cancellationToken).ConfigureAwait(false);
                            return Result(owned, processed);
                        }

                        // A near-deadline target call may have committed under the old
                        // lease. Renew before the checkpoint CAS; replay uses the receipt
                        // if ownership was lost in the meantime.
                        owned = await WithDeadline(ct => _checkpoints.RenewAsync(owned, ct), cancellationToken).ConfigureAwait(false);
                    }
                    catch (HttpRequestException exception) when (exception.StatusCode == HttpStatusCode.Conflict)
                    {
                        owned = await FailAsync(owned, "effect-conflict", streamEvent.SequenceNumber, true, sweepOwner, cancellationToken).ConfigureAwait(false);
                        return Result(owned, processed);
                    }
                    catch (HttpRequestException exception) when (HttpTrustedEffectSubmitter.IsLocalBodySizeRefusal(exception))
                    {
                        owned = await FailAsync(owned, "effect-request-too-large", streamEvent.SequenceNumber, true, sweepOwner, cancellationToken).ConfigureAwait(false);
                        return Result(owned, processed);
                    }
                    catch (ProcessReadAdmissionException)
                    {
                        owned = await RecordReadPressureAsync(owned, streamEvent.SequenceNumber, sweepOwner, cancellationToken).ConfigureAwait(false);
                        return Result(owned, processed);
                    }
                    catch (Exception exception) when (IsOperational(exception, cancellationToken))
                    {
                        owned = await FailAsync(owned, "effect-unknown", streamEvent.SequenceNumber, false, sweepOwner, cancellationToken).ConfigureAwait(false);
                        return Result(owned, processed);
                    }
                }

                owned = await WithDeadline(ct => _checkpoints.UpdateOwnedAsync(owned, state => state with
                {
                    Checkpoint = streamEvent.SequenceNumber,
                    PendingPlan = null,
                    Status = ProcessSourceStatus.Incomplete,
                    Attempts = 0,
                    ReasonCode = null,
                    FailureSequence = null,
                }, ct, sweepOwner), cancellationToken).ConfigureAwait(false);
                processed++;
            }

            owned = await WithDeadline(ct => _checkpoints.UpdateOwnedAsync(owned, state => state with
            {
                Status = page.Metadata.IsTruncated ? ProcessSourceStatus.Incomplete : ProcessSourceStatus.Active,
                Attempts = 0,
                ReasonCode = null,
                FailureSequence = null,
            }, ct, sweepOwner), cancellationToken).ConfigureAwait(false);
            return Result(owned, processed);
        }
        finally
        {
            try
            {
                await WithDeadline(ct => _checkpoints.ReleaseAsync(owned, ct), CancellationToken.None).ConfigureAwait(false);
            }
            catch (Exception)
            {
                // The durable lease expires; a later pass retries under a new fence.
            }
        }
    }

    private void ValidatePage(StreamReadRequest request, StreamReadPage page)
    {
        long last = StreamReadPageValidator.ValidateAndGetNextSequence(request, page);
        if ((!page.Metadata.IsTruncated && last != page.Metadata.LatestSequence)
            || page.Metadata.IsTruncated && page.Metadata.LatestSequence <= last)
        {
            throw new InvalidOperationException("Process page head metadata is inconsistent.");
        }

        long expected = request.FromSequence;
        int sourceBytes = 0;
        foreach (StreamReadEvent streamEvent in page.Events)
        {
            expected = checked(expected + 1);
            int serializedBytes = JsonSerializer.SerializeToUtf8Bytes(streamEvent).Length;
            sourceBytes = checked(sourceBytes + serializedBytes);
            if (streamEvent.SequenceNumber != expected || serializedBytes > _options.MaxEventBytes || sourceBytes > _options.MaxPageBytes)
            {
                throw new InvalidOperationException("Process page has a gap or exceeds byte limits.");
            }
        }
    }

    private Task<IReadOnlyList<ProcessEffect>> CaptureEnvelopeAsync(ProcessSource source, StreamReadEvent streamEvent, CancellationToken cancellationToken)
        => WithReadDeadline(async ct =>
        {
            IReadOnlyList<ProcessEffect> translated = await _translator.TranslateAsync(source, streamEvent, ct).ConfigureAwait(false);
            return CaptureEffects(source, streamEvent, translated, cancellationToken, ct);
        }, cancellationToken);

    private IReadOnlyList<ProcessEffect> CaptureEffects(
        ProcessSource source,
        StreamReadEvent streamEvent,
        IReadOnlyList<ProcessEffect> translated,
        CancellationToken cancellationToken,
        CancellationToken deadlineToken = default)
    {
        ThrowIfCaptureCanceled(cancellationToken, deadlineToken);
        if (translated is null)
        {
            throw new InvalidOperationException("Process translation exceeds effect limits.");
        }

        int declaredCount = translated.Count;
        ThrowIfCaptureCanceled(cancellationToken, deadlineToken);
        if (declaredCount < 0 || declaredCount > _options.MaxEffectsPerEnvelope)
        {
            throw new InvalidOperationException("Process translation exceeds effect limits.");
        }

        int envelopeBytes = 0;
        var ordinals = new HashSet<(string, string, string, long)>();
        var effects = new List<ProcessEffect>(declaredCount);
        using IEnumerator<ProcessEffect> enumerator = translated.GetEnumerator()
            ?? throw new InvalidOperationException("Process translation contains invalid or duplicate effects.");
        while (true)
        {
            ThrowIfCaptureCanceled(cancellationToken, deadlineToken);
            if (!enumerator.MoveNext())
            {
                break;
            }

            ThrowIfCaptureCanceled(cancellationToken, deadlineToken);
            if (effects.Count >= _options.MaxEffectsPerEnvelope)
            {
                throw new InvalidOperationException("Process translation exceeds effect limits.");
            }

            ProcessEffect effect = enumerator.Current;
            ThrowIfCaptureCanceled(cancellationToken, deadlineToken);
            if (effect is null || effect.CommandPayload is null || string.IsNullOrWhiteSpace(effect.CommandType)
                || !ordinals.Add((effect.Kind, effect.TargetDomain, effect.TargetAggregate, effect.Ordinal)))
            {
                throw new InvalidOperationException("Process translation contains invalid or duplicate effects.");
            }

            _ = EffectIdentityCodec.ComputeEffectId(new EffectIdentity(source.Tenant, source.Domain, source.Aggregate,
                streamEvent.SequenceNumber, effect.Kind, effect.TargetDomain, effect.TargetAggregate, effect.Ordinal));
            envelopeBytes = checked(envelopeBytes + effect.CommandPayload.Length + Encoding.UTF8.GetByteCount(effect.CommandType));
            if (envelopeBytes > _options.MaxCommandBytesPerEnvelope)
                throw new InvalidOperationException("Process translation exceeds command byte limits.");
            effects.Add(effect with { CommandPayload = [.. effect.CommandPayload] });
        }

        ThrowIfCaptureCanceled(cancellationToken, deadlineToken);
        return effects;
    }

    private static void ThrowIfCaptureCanceled(CancellationToken cancellationToken, CancellationToken deadlineToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        deadlineToken.ThrowIfCancellationRequested();
    }

    private static TrustedEffectSubmission CreateSubmission(ProcessSource source, long sequence, ProcessEffect effect)
    {
        var identity = new EffectIdentity(source.Tenant, source.Domain, source.Aggregate, sequence,
            effect.Kind, effect.TargetDomain, effect.TargetAggregate, effect.Ordinal);
        string messageId = EffectIdentityCodec.ComputeMessageId(identity);
        return new TrustedEffectSubmission(identity, effect.CommandType, effect.CommandPayload, messageId, messageId);
    }

    private static string EvidenceDigest(StreamReadEvent envelope, IReadOnlyList<ProcessEffect> effects)
        => Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new
        {
            envelope.SequenceNumber, envelope.MessageId, envelope.EventTypeName, envelope.Payload,
            envelope.SerializationFormat, envelope.MetadataVersion, envelope.PayloadVersion,
            Effects = effects.Select(static effect => new
            {
                effect.Kind, effect.Ordinal, effect.TargetDomain, effect.TargetAggregate, effect.CommandType, effect.CommandPayload,
            }),
        })));

    private Task<ProcessSourceState> RecordReadPressureAsync(ProcessSourceState owned, long? sequence, ProcessSweepState? sweepOwner, CancellationToken cancellationToken)
        => WithDeadline(ct => _checkpoints.UpdateOwnedAsync(owned, state => state with
        {
            Status = ProcessSourceStatus.Retrying,
            ReasonCode = "read-worker-exhausted",
            FailureSequence = sequence,
        }, ct, sweepOwner), cancellationToken);

    private async Task<ProcessSourceState> FailAsync(ProcessSourceState owned, string reason, long? sequence, bool quarantine, ProcessSweepState? sweepOwner, CancellationToken cancellationToken)
        => await WithDeadline(ct => _checkpoints.UpdateOwnedAsync(owned, state => state with
        {
            Status = quarantine ? ProcessSourceStatus.Quarantined : state.Attempts + 1 >= _options.RetryLimit ? ProcessSourceStatus.Parked : ProcessSourceStatus.Retrying,
            Attempts = quarantine ? state.Attempts : state.Attempts + 1,
            ReasonCode = reason,
            FailureSequence = sequence,
        }, ct, sweepOwner), cancellationToken).ConfigureAwait(false);

    private static ProcessRunResult Result(ProcessSourceState state, int processed) => new(state.Checkpoint, state.Status, processed, state.ReasonCode);

    private Task<T> WithDeadline<T>(Func<CancellationToken, Task<T>> operation, CancellationToken cancellationToken)
        => ProcessReadDeadline.RunDeadlineAsync(operation, _options.OperationTimeout, cancellationToken);

    private Task WithDeadline(Func<CancellationToken, Task> operation, CancellationToken cancellationToken)
        => ProcessReadDeadline.RunDeadlineAsync(operation, _options.OperationTimeout, cancellationToken);

    private Task<T> WithEffectDeadline<T>(Func<CancellationToken, Task<T>> operation, CancellationToken cancellationToken)
        => ProcessReadDeadline.RunEffectAsync(operation, _options.OperationTimeout, cancellationToken);

    private Task<T> WithReadDeadline<T>(Func<CancellationToken, Task<T>> operation, CancellationToken cancellationToken)
        => ProcessReadDeadline.RunAsync(operation, _options.OperationTimeout, cancellationToken);

    private static bool IsOperational(Exception exception, CancellationToken cancellationToken)
        => exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested;
}
