using System.Net;
using System.Net.Mime;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;

using Microsoft.Extensions.Logging;
using Microsoft.Net.Http.Headers;

using WhateverDotNet.API.Abstractions.Exceptions;

namespace WhateverDotNet.API.Abstractions;

/// <summary>
/// Base class for JSON-based REST API clients.
/// Provides helper methods for sending JSON requests, deserializing JSON responses,
/// and raising <see cref="RequestSent"/> / <see cref="ResponseReceived"/> events for custom API-call logging.
/// </summary>
/// <param name="options">Client configuration options (base URL, timeout).</param>
/// <param name="loggerFactory">Optional logger factory for structured tracing.</param>
public class BaseJsonRestClient(
    BaseJsonRestClientOptions options,
    ILoggerFactory? loggerFactory = null)
    : IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
    };
    
    /// <summary>
    /// Optional logger for recording API call details in structured logs (e.g. for debugging or telemetry).
    /// </summary>
    // ReSharper disable once InconsistentNaming
    protected readonly ILogger<BaseJsonRestClient>? _logger =
        loggerFactory?.CreateLogger<BaseJsonRestClient>();
    
    /// <summary>
    /// Client configuration options (base URL, timeout).
    /// </summary>
    // ReSharper disable once InconsistentNaming
    protected readonly BaseJsonRestClientOptions _options = options
        ?? throw new ArgumentNullException(nameof(options));

    /// <summary>
    /// Decorated regular <see cref="HttpClient"/>.
    /// </summary>
    // ReSharper disable once InconsistentNaming
    protected HttpClient? _httpClient;

    /// <summary>
    /// Raised before an HTTP request is sent.
    /// Subscribe to this event to record API-call steps in test output or other custom loggers.
    /// </summary>
    public EventHandler<CustomApiCallLoggerEventArgs>? RequestSent;

    /// <summary>
    /// Raised after the HTTP response is received for a sent request.
    /// Subscribe to this event to record response-related steps in test output or other custom loggers.
    /// </summary>
    public EventHandler<CustomApiCallLoggerEventArgs>? ResponseReceived;

    /// <summary>
    /// Disposes the underlying <see cref="HttpClient"/> (if created).
    /// </summary>
    public virtual void Dispose()
    {
        _httpClient?.Dispose();
    }

    /// <summary>
    /// Attempts to deserialize the response content as JSON into <typeparamref name="TResponse"/>.
    /// </summary>
    /// <param name="responseMessage">HTTP response message.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <typeparam name="TResponse">Expected response DTO type.</typeparam>
    /// <returns>
    /// A tuple containing the deserialized response (or <see langword="default"/> when content is empty or invalid)
    /// and the original <paramref name="responseMessage"/>.
    /// </returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="responseMessage"/> or its content is <see langword="null"/>.</exception>
    protected static async Task<(TResponse? Response, HttpResponseMessage Message)> DeserializeResponseAsJsonAsync<TResponse>(
        HttpResponseMessage responseMessage,
        CancellationToken cancellationToken = default)
    {
        if (responseMessage?.Content is null)
        {
            throw new ArgumentNullException(nameof(responseMessage));
        }

        string responseContent = await responseMessage
            .Content
            .ReadAsStringAsync(cancellationToken)
            .ConfigureAwait(false);
        
        if (string.IsNullOrWhiteSpace(responseContent))
        {
            return (default, responseMessage);
        }

        try
        {
            TResponse? deserializedResponse = JsonSerializer.Deserialize<TResponse>(responseContent, JsonOptions);
            return (deserializedResponse, responseMessage);
        }
        catch (Exception)
        {
            return (default, responseMessage);
        }
    }

    /// <summary>
    /// Creates and configures an <see cref="HttpClient"/> for this API client.
    /// </summary>
    /// <param name="authorizationToken">Authorization token/header value to send with requests.</param>
    /// <param name="additionalHeaders">Optional additional headers to attach to all requests.</param>
    /// <returns>A configured <see cref="HttpClient"/> instance.</returns>
    /// <exception cref="ArgumentException">
    /// Thrown when <paramref name="authorizationToken"/> is blank, or when <see cref="BaseJsonRestClientOptions.BaseUrl"/> is not set.
    /// </exception>
    public virtual HttpClient CreateClient(
        string authorizationToken,
        IReadOnlyDictionary<string, string>? additionalHeaders = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(authorizationToken);
        ArgumentException.ThrowIfNullOrWhiteSpace(_options.BaseUrl, nameof(_options.BaseUrl));
        
        _httpClient?.Dispose();

        HttpClient httpClient = new ()
        {
            BaseAddress = new Uri(_options.BaseUrl),
            Timeout = _options.Timeout,
        };

        if (additionalHeaders != null)
        {
            foreach ((string headerName, string headerValue) in additionalHeaders)
            {
                httpClient
                    .DefaultRequestHeaders
                    .TryAddWithoutValidation(headerName, headerValue);
            }
        }
        
        httpClient
            .DefaultRequestHeaders
            .TryAddWithoutValidation(HeaderNames.Accept, MediaTypeNames.Application.Json);
        httpClient
            .DefaultRequestHeaders
            .Add(HeaderNames.Authorization, authorizationToken);
        
        return _httpClient = httpClient;
    }

    /// <summary>
    /// Creates request content for a JSON payload.
    /// </summary>
    /// <param name="payload">Serialized JSON payload.</param>
    /// <returns>A <see cref="StringContent"/> with JSON media type and UTF-8 encoding.</returns>
    protected virtual StringContent CreateJsonContent(string payload)
        => new StringContent(payload, Encoding.UTF8, MediaTypeNames.Application.Json);

    /// <summary>
    /// Executes an API call and asserts that its result matches the expected HTTP status code.
    /// </summary>
    /// <param name="invocationFunction">Function performing the API call and returning deserialized response and raw message.</param>
    /// <param name="assertionFunction">Function validating the response returned by the API call.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <typeparam name="TResponse">Response DTO type.</typeparam>
    /// <returns>The deserialized response.</returns>
    public virtual async Task<TResponse> InvokeAndAssertAsync<TResponse>(
        Func<CancellationToken, Task<(TResponse? Response, HttpResponseMessage Message)>> invocationFunction,
        Func<(TResponse? Response, HttpResponseMessage Message), HttpStatusCode, TResponse> assertionFunction,
        CancellationToken cancellationToken = default)
    {
        (TResponse? Response, HttpResponseMessage Message) result =
            await invocationFunction(cancellationToken).ConfigureAwait(false);
        return assertionFunction(result, HttpStatusCode.OK);
    }

    /// <summary>
    /// Sends an HTTP DELETE request and attempts to deserialize the response as JSON.
    /// </summary>
    /// <param name="endpointPath">Endpoint path relative to <see cref="BaseJsonRestClientOptions.BaseUrl"/>.</param>
    /// <param name="requestBody">Optional request body object to serialize as JSON.</param>
    /// <param name="additionalHeaders">Optional request headers.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <param name="callerClientMethodName">Caller method name used for logging.</param>
    /// <typeparam name="TResponse">Response DTO type.</typeparam>
    /// <returns>A tuple with the deserialized response (if any) and the raw HTTP message.</returns>
    public virtual async Task<(TResponse? Response, HttpResponseMessage Message)> TryDeleteAsJsonAsync<TResponse>(
        string endpointPath,
        object? requestBody = null,
        IReadOnlyDictionary<string, string>? additionalHeaders = null,
        CancellationToken cancellationToken = default,
        [CallerMemberName] string? callerClientMethodName = null)
    {
        HttpResponseMessage responseMessage =
            await SendAsJsonAsync(
                    HttpMethod.Delete,
                    endpointPath,
                    requestBody,
                    additionalHeaders,
                    callerClientMethodName,
                    cancellationToken)
                .ConfigureAwait(false);
        return await DeserializeResponseAsJsonAsync<TResponse>(
                responseMessage,
                cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Sends an HTTP GET request and attempts to deserialize the response as JSON.
    /// </summary>
    /// <param name="endpointPath">Endpoint path relative to <see cref="BaseJsonRestClientOptions.BaseUrl"/>.</param>
    /// <param name="additionalHeaders">Optional request headers.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <param name="callerClientMethodName">Caller method name used for logging.</param>
    /// <typeparam name="TResponse">Response DTO type.</typeparam>
    /// <returns>A tuple with the deserialized response (if any) and the raw HTTP message.</returns>
    public virtual async Task<(TResponse? Response, HttpResponseMessage Message)> TryGetAsJsonAsync<TResponse>(
        string endpointPath,
        IReadOnlyDictionary<string, string>? additionalHeaders = null,
        CancellationToken cancellationToken = default,
        [CallerMemberName] string? callerClientMethodName = null)
    {
        HttpResponseMessage responseMessage =
            await SendAsJsonAsync(
                    HttpMethod.Get,
                    endpointPath,
                    null,
                    additionalHeaders,
                    callerClientMethodName,
                    cancellationToken)
                .ConfigureAwait(false);
        return await DeserializeResponseAsJsonAsync<TResponse>(
                responseMessage,
                cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Sends an HTTP POST request and attempts to deserialize the response as JSON.
    /// </summary>
    /// <param name="endpointPath">Endpoint path relative to <see cref="BaseJsonRestClientOptions.BaseUrl"/>.</param>
    /// <param name="additionalHeaders">Optional request headers.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <param name="callerClientMethodName">Caller method name used for logging.</param>
    /// <typeparam name="TResponse">Response DTO type.</typeparam>
    /// <returns>A tuple with the deserialized response (if any) and the raw HTTP message.</returns>
    public virtual Task<(TResponse? Response, HttpResponseMessage Message)> TryPostAsJsonAsync<TResponse>(
        string endpointPath,
        IReadOnlyDictionary<string, string>? additionalHeaders = null,
        CancellationToken cancellationToken = default,
        [CallerMemberName] string? callerClientMethodName = null)
        => TryPostAsJsonAsync<TResponse>(
            endpointPath, null, additionalHeaders, cancellationToken, callerClientMethodName);

    /// <summary>
    /// Sends an HTTP POST request and attempts to deserialize the response as JSON.
    /// </summary>
    /// <param name="endpointPath">Endpoint path relative to <see cref="BaseJsonRestClientOptions.BaseUrl"/>.</param>
    /// <param name="requestBody">Request body object to serialize as JSON.</param>
    /// <param name="additionalHeaders">Optional request headers.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <param name="callerClientMethodName">Caller method name used for logging.</param>
    /// <typeparam name="TResponse">Response DTO type.</typeparam>
    /// <returns>A tuple with the deserialized response (if any) and the raw HTTP message.</returns>
    public virtual async Task<(TResponse? Response, HttpResponseMessage Message)> TryPostAsJsonAsync<TResponse>(
        string endpointPath,
        object? requestBody,
        IReadOnlyDictionary<string, string>? additionalHeaders = null,
        CancellationToken cancellationToken = default,
        [CallerMemberName] string? callerClientMethodName = null)
    {
        HttpResponseMessage responseMessage =
            await SendAsJsonAsync(
                    HttpMethod.Post,
                    endpointPath,
                    requestBody,
                    additionalHeaders,
                    callerClientMethodName,
                    cancellationToken)
                .ConfigureAwait(false);
        return await DeserializeResponseAsJsonAsync<TResponse>(
                responseMessage,
                cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Sends an HTTP PUT request and attempts to deserialize the response as JSON.
    /// </summary>
    /// <param name="endpointPath">Endpoint path relative to <see cref="BaseJsonRestClientOptions.BaseUrl"/>.</param>
    /// <param name="requestBody">Request body object to serialize as JSON.</param>
    /// <param name="additionalHeaders">Optional request headers.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <param name="callerClientMethodName">Caller method name used for logging.</param>
    /// <typeparam name="TResponse">Response DTO type.</typeparam>
    /// <returns>A tuple with the deserialized response (if any) and the raw HTTP message.</returns>
    public virtual async Task<(TResponse? Response, HttpResponseMessage Message)> TryPutAsJsonAsync<TResponse>(
        string endpointPath,
        object? requestBody,
        IReadOnlyDictionary<string, string>? additionalHeaders = null,
        CancellationToken cancellationToken = default,
        [CallerMemberName] string? callerClientMethodName = null)
    {
        HttpResponseMessage responseMessage =
            await SendAsJsonAsync(
                HttpMethod.Put,
                endpointPath,
                requestBody,
                additionalHeaders,
                callerClientMethodName,
                cancellationToken)
            .ConfigureAwait(false);
        return await DeserializeResponseAsJsonAsync<TResponse>(
                responseMessage,
                cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Sends an HTTP request with an optional JSON body and logs it using configured loggers.
    /// </summary>
    /// <param name="method">HTTP method.</param>
    /// <param name="endpointPath">Endpoint path relative to <see cref="BaseJsonRestClientOptions.BaseUrl"/>.</param>
    /// <param name="requestBody">Optional request body object to serialize as JSON.</param>
    /// <param name="additionalHeaders">Optional request headers.</param>
    /// <param name="callerClientMethodName">Caller method name used for logging.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The raw <see cref="HttpResponseMessage"/>.</returns>
    /// <exception cref="HttpClientNotInitializedException">
    /// Thrown when <see cref="_httpClient"/> is not initialized.
    /// </exception>
    protected virtual async Task<HttpResponseMessage> SendAsJsonAsync(
        HttpMethod method,
        string endpointPath,
        object? requestBody,
        IReadOnlyDictionary<string, string>? additionalHeaders = null,
        string? callerClientMethodName = null,
        CancellationToken cancellationToken = default)
    {
        if (_httpClient == null)
        {
            throw new HttpClientNotInitializedException();
        }
        
        HttpRequestMessage request = new (method, endpointPath);

        if (additionalHeaders is not null && additionalHeaders.Count > 0)
        {
            foreach ((string headerName, string headerValue) in additionalHeaders)
            {
                request.Headers.TryAddWithoutValidation(headerName, headerValue);
            }
        }

        string? serializedPayload = SerializeJsonPayload(requestBody);
        
        if (serializedPayload is not null)
        {
            request.Content = CreateJsonContent(serializedPayload);
        }
        
        _logger?.LogTrace(
            "Sending '{HttpMethod}' request to endpoint '{EndpointPath}' with body: '''{RequestBody}'''",
            method,
            endpointPath,
            requestBody);
        
        CustomApiCallLoggerEventArgs eventArgs = new(
            callerClientMethodName,
            method.ToString(),
            endpointPath,
            serializedPayload);

        OnRequestSent(eventArgs);

        HttpResponseMessage responseMessage =
            await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);

        OnResponseReceived(eventArgs);

        return responseMessage;
    }
    
    /// <summary>
    /// Serializes an object into JSON using the default serializer settings of this base client.
    /// </summary>
    /// <param name="payload">Payload object.</param>
    /// <returns>Serialized JSON, or <see langword="null"/> when <paramref name="payload"/> is <see langword="null"/>.</returns>
    protected virtual string? SerializeJsonPayload(object? payload)
        => payload is null
            ? null
            : JsonSerializer.Serialize(payload, JsonOptions);

    private void OnRequestSent(CustomApiCallLoggerEventArgs args)
    {
        RequestSent?.Invoke(this, args);
    }

    private void OnResponseReceived(CustomApiCallLoggerEventArgs args)
    {
        ResponseReceived?.Invoke(this, args);
    }
}