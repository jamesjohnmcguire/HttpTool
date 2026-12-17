//////////////////////////////////////////////////////////////////////////////
// <copyright file="RedirectInspector.cs" company="Digital Zen Works">
// Copyright © 2016 - 2026 James John McGuire.
// </copyright>
//////////////////////////////////////////////////////////////////////////////

namespace WebTools;

using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Serilog;

#nullable enable

/// <summary>
/// Inspects HTTP redirects without storing cookies or reading page content.
/// </summary>
public static class RedirectInspector
{
	private static readonly HttpClient Client = new(new HttpClientHandler
	{
		AllowAutoRedirect = false,
		CheckCertificateRevocationList = true,
		UseCookies = false
	});

	/// <summary>
	/// Inspects a link and optionally follows same-origin redirects.
	/// </summary>
	/// <param name="uri">The initial HTTP or HTTPS address.</param>
	/// <param name="method">HEAD or GET for each request.</param>
	/// <param name="maximumRedirects">The number of redirects to follow.
	/// Zero returns just the initial response.</param>
	/// <param name="cancellationToken">Cancels outstanding requests.</param>
	/// <returns>Responses in request order, including the last destination
	/// even when the inspector stops before requesting it.</returns>
	public static async Task<IReadOnlyList<RedirectResponse>> InspectAsync(
		Uri uri,
		HttpMethod method,
		int maximumRedirects = 0,
		CancellationToken cancellationToken = default)
	{
		ValidateArguments(uri, method, maximumRedirects);

		List<RedirectResponse> responses = new();
		Uri current = uri;

		while (responses.Count <= maximumRedirects)
		{
			RedirectResponse response = await RequestAsync(
				current, method, cancellationToken).ConfigureAwait(false);

			responses.Add(response);

			Uri? destination = response.Location;
			if (destination == null || !CanFollow(uri, destination))
			{
				break;
			}

			current = destination;
		}

		return responses;
	}

	private static bool CanFollow(Uri origin, Uri destination)
	{
		bool allowed = destination.Scheme == origin.Scheme &&
			destination.IdnHost == origin.IdnHost &&
			destination.Port == origin.Port &&
			destination.UserInfo.Length == 0;

		return allowed;
	}

	private static Uri? GetDestination(Uri uri, HttpResponseMessage response)
	{
		Uri? destination = null;
		int statusCode = (int)response.StatusCode;

		if (statusCode is 301 or 302 or 303 or 307 or 308)
		{
			Uri? location = response.Headers.Location;
			if (location != null)
			{
				Uri.TryCreate(uri, location, out destination);
			}
		}

		return destination;
	}

	private static async Task<RedirectResponse> RequestAsync(
		Uri uri,
		HttpMethod method,
		CancellationToken cancellationToken)
	{
		using HttpRequestMessage request = new(method, uri);
		using HttpResponseMessage response = await Client.SendAsync(
			request,
			HttpCompletionOption.ResponseHeadersRead,
			cancellationToken).ConfigureAwait(false);

		Log.Debug(
			"Redirect inspection returned HTTP {StatusCode}",
			(int)response.StatusCode);

		Uri? destination = GetDestination(uri, response);
		RedirectResponse result = new(response.StatusCode, destination);

		return result;
	}

	private static void ValidateArguments(
		Uri uri, HttpMethod method, int maximumRedirects)
	{
#if NET6_0_OR_GREATER
		ArgumentNullException.ThrowIfNull(uri);
#else
		if (uri == null)
		{
			throw new ArgumentNullException(nameof(uri));
		}
#endif

		if (!uri.IsAbsoluteUri ||
			(uri.Scheme != Uri.UriSchemeHttp &&
				uri.Scheme != Uri.UriSchemeHttps) ||
			uri.UserInfo.Length != 0)
		{
			throw new ArgumentException(null, nameof(uri));
		}

		if (method != HttpMethod.Head && method != HttpMethod.Get)
		{
			throw new ArgumentException(null, nameof(method));
		}

#if NET8_0_OR_GREATER
		ArgumentOutOfRangeException.ThrowIfNegative(maximumRedirects);
#else
		if (maximumRedirects < 0)
		{
			throw new ArgumentOutOfRangeException(nameof(maximumRedirects));
		}
#endif
	}
}
