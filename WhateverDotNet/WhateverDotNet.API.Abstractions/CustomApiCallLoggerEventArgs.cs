using System.Runtime.CompilerServices;

namespace WhateverDotNet.API.Abstractions;

/// <summary>
/// Event data raised by <see cref="BaseJsonRestClient"/> when an API call is sent or a response is received.
/// </summary>
/// <param name="ClientMethodName">Name of the calling client method (typically supplied via <see cref="CallerMemberNameAttribute"/>).</param>
/// <param name="HttpMethod">HTTP method used for the call (for example, <c>GET</c> or <c>POST</c>).</param>
/// <param name="EndpointPath">Endpoint path relative to <see cref="BaseJsonRestClientOptions.BaseUrl"/>.</param>
/// <param name="SerializedPayload">Serialized JSON request body, or <see langword="null"/> when the request has no body.</param>
public record struct CustomApiCallLoggerEventArgs(
    string? ClientMethodName,
    string HttpMethod,
    string EndpointPath,
    string? SerializedPayload);