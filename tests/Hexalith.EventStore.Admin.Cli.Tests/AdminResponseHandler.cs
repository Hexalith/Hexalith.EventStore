using System.Net;
using System.Net.Http.Json;

using Hexalith.Commons.UniqueIds;
using Hexalith.EventStore.Admin.Abstractions.Audit;
using Hexalith.EventStore.Admin.Abstractions.Models.Common;

namespace Hexalith.EventStore.Admin.Cli.Tests;

/// <summary>Captures the request before disposal and models an audited controller reply.</summary>
internal sealed class AdminResponseHandler(HttpResponseMessage response) : HttpMessageHandler
{
    /// <summary>Gets the last request metadata.</summary>
    internal HttpRequestMessage? LastRequest { get; private set; }

    /// <summary>Gets the body observed on the wire.</summary>
    internal string? Body { get; private set; }

    /// <summary>Creates a JSON reply including durable evidence for terminal successes.</summary>
    internal static AdminResponseHandler Create(object body, HttpStatusCode status)
    {
        HttpResponseMessage response = new(status);
        if (body is AdminOperationResult { Success: true } receipt && status == HttpStatusCode.OK)
        {
            string audit = UniqueIdHelper.GenerateSortableUniqueStringId();
            response.Headers.Add(AdminAuditHeaders.AuditId, audit);
            response.Headers.Add(AdminAuditHeaders.AuditState, "succeeded");
            body = receipt with { AuditId = audit, State = "succeeded" };
        }

        response.Content = JsonContent.Create(body);
        return new(response);
    }

    /// <inheritdoc/>
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        LastRequest = request;
        if (request.Content is not null)
        {
            Body = await request.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        }

        if (response.Headers.Contains(AdminAuditHeaders.AuditId))
        {
            response.Headers.Add(AdminAuditHeaders.OperationId, request.Headers.GetValues(AdminAuditHeaders.IdempotencyKey).Single());
        }

        return response;
    }
}
