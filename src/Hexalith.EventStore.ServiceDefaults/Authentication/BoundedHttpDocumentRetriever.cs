using System.Text;

using Microsoft.IdentityModel.Protocols;

namespace Hexalith.EventStore.ServiceDefaults.Authentication;

/// <summary>
/// Retrieves authority discovery and signing-key documents within the caller's cancellation deadline and a bounded
/// response size, without hidden retries or ignored cancellation tokens.
/// </summary>
/// <param name="httpClient">The authority HTTP client.</param>
/// <param name="requireHttps">Whether retrieved metadata and JWKS endpoints must use HTTPS.</param>
/// <param name="maximumResponseBytes">The maximum permitted response body size in bytes.</param>
internal sealed class BoundedHttpDocumentRetriever(
    HttpClient httpClient,
    bool requireHttps,
    long maximumResponseBytes = BoundedHttpDocumentRetriever.DefaultMaximumResponseBytes) : IDocumentRetriever
{
    /// <summary>Gets the default maximum response body size in bytes for authority discovery and JWKS documents.</summary>
    internal const long DefaultMaximumResponseBytes = 1024 * 1024;

    /// <inheritdoc />
    public async Task<string> GetDocumentAsync(string address, CancellationToken cancel)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(address);
        string trimmed = address.Trim();
        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out Uri? uri)
            || !string.IsNullOrEmpty(uri.UserInfo)
            || !string.IsNullOrEmpty(uri.Fragment))
        {
            throw new InvalidOperationException("Metadata address must be an absolute URI without user info or fragment.");
        }

        bool schemeAllowed = string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)
            || (!requireHttps && string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase));
        if (!schemeAllowed)
        {
            throw new InvalidOperationException("Metadata address must use HTTPS.");
        }

        cancel.ThrowIfCancellationRequested();
        using var request = new HttpRequestMessage(HttpMethod.Get, uri);
        using HttpResponseMessage response = await httpClient
            .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancel)
            .ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException($"Metadata request failed with status {(int)response.StatusCode}.");
        }

        if (response.Content.Headers.ContentLength > maximumResponseBytes)
        {
            throw new InvalidDataException("Metadata response exceeds its bound.");
        }

        using Stream input = await response.Content.ReadAsStreamAsync(cancel).ConfigureAwait(false);
        using var output = new MemoryStream();
        byte[] buffer = new byte[8192];
        while (true)
        {
            int requested = (int)Math.Min(buffer.Length, maximumResponseBytes + 1 - output.Length);
            int read = await input.ReadAsync(buffer.AsMemory(0, requested), cancel).ConfigureAwait(false);
            if (read == 0)
            {
                break;
            }

            output.Write(buffer, 0, read);
            if (output.Length > maximumResponseBytes)
            {
                throw new InvalidDataException("Metadata response exceeds its bound.");
            }
        }

        output.Position = 0;
        using var reader = new StreamReader(output, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        return reader.ReadToEnd();
    }
}
