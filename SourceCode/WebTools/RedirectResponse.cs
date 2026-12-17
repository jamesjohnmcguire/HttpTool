//////////////////////////////////////////////////////////////////////////////
// <copyright file="RedirectResponse.cs" company="Digital Zen Works">
// Copyright © 2016 - 2026 James John McGuire.
// </copyright>
//////////////////////////////////////////////////////////////////////////////

namespace WebTools;

using System;
using System.Net;

#nullable enable

/// <summary>
/// Describes one response in a redirect chain.
/// </summary>
public sealed class RedirectResponse
{
	/// <summary>
	/// Initializes a new instance of the <see cref="RedirectResponse"/> class.
	/// </summary>
	/// <param name="statusCode">The status received from the server.</param>
	/// <param name="location">The resolved redirect destination.</param>
	internal RedirectResponse(HttpStatusCode statusCode, Uri? location)
	{
		StatusCode = statusCode;
		Location = location;
	}

	/// <summary>
	/// Gets the HTTP status, including errors returned by the server.
	/// </summary>
	public HttpStatusCode StatusCode { get; }

	/// <summary>
	/// Gets the absolute redirect destination, or null when absent.
	/// The destination may contain private tokens.
	/// </summary>
	public Uri? Location { get; }
}
