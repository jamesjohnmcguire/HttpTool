//////////////////////////////////////////////////////////////////////////////
// <copyright file="RedirectInspectorTests.cs" company="Digital Zen Works">
// Copyright © 2016 - 2026 James John McGuire.
// </copyright>
//////////////////////////////////////////////////////////////////////////////

namespace WebTools.Test;

using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

internal sealed class RedirectInspectorTests
{
	[Test]
	public static async Task InspectAsync_Default_StopsAtRelativeRedirect()
	{
		using TcpListener server = StartServer();
		Uri uri = new($"http://{server.LocalEndpoint}/alerts/start");
		using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(5));

		Task<IReadOnlyList<RedirectResponse>> inspection =
			RedirectInspector.InspectAsync(
				uri, HttpMethod.Head, cancellationToken: timeout.Token);

		await RespondAsync(
			server,
			"HEAD /alerts/start",
			"302 Found",
			"next?key=example",
			timeout.Token).ConfigureAwait(false);

		IReadOnlyList<RedirectResponse> responses =
			await inspection.ConfigureAwait(false);

		Uri expected = new(uri, "/alerts/next?key=example");
		Assert.That(responses, Has.Count.EqualTo(1));
		Assert.That(responses[0].StatusCode, Is.EqualTo(HttpStatusCode.Found));
		Assert.That(responses[0].Location, Is.EqualTo(expected));
	}

	[Test]
	public static async Task InspectAsync_Limit_StopsWithoutSendingCookies()
	{
		using TcpListener server = StartServer();
		Uri uri = new($"http://{server.LocalEndpoint}/start");
		using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(5));

		Task<IReadOnlyList<RedirectResponse>> inspection =
			RedirectInspector.InspectAsync(
				uri, HttpMethod.Get, 1, timeout.Token);

		await RespondAsync(
			server,
			"GET /start",
			"303 See Other",
			"/next",
			timeout.Token).ConfigureAwait(false);
		await RespondAsync(
			server,
			"GET /next",
			"307 Temporary Redirect",
			"/start",
			timeout.Token).ConfigureAwait(false);

		IReadOnlyList<RedirectResponse> responses =
			await inspection.ConfigureAwait(false);

		Assert.That(responses, Has.Count.EqualTo(2));
		Assert.That(responses[1].Location, Is.EqualTo(uri));
	}

	[TestCase("403 Forbidden", "/other", null)]
	[TestCase("405 Method Not Allowed", null, null)]
	[TestCase("200 OK", "/other", null)]
	[TestCase("301 Moved Permanently", null, null)]
	[TestCase(
		"308 Permanent Redirect", "//127.0.0.1:1/", "http://127.0.0.1:1/")]
	public static async Task InspectAsync_StopsAtBoundary(
		string status, string? location, string? expected)
	{
		using TcpListener server = StartServer();
		Uri uri = new($"http://{server.LocalEndpoint}/start");
		using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(5));

		Task<IReadOnlyList<RedirectResponse>> inspection =
			RedirectInspector.InspectAsync(
				uri, HttpMethod.Head, 2, timeout.Token);

		await RespondAsync(
			server, "HEAD /start", status, location, timeout.Token).
			ConfigureAwait(false);

		IReadOnlyList<RedirectResponse> responses =
			await inspection.ConfigureAwait(false);

		Assert.That(responses, Has.Count.EqualTo(1));
		Assert.That(status, Does.StartWith($"{(int)responses[0].StatusCode}"));
		Assert.That(responses[0].Location?.AbsoluteUri, Is.EqualTo(expected));
	}

	[Test]
	public static async Task InspectAsync_RejectsPost()
	{
		Uri uri = new("http://127.0.0.1:1/");
		await Assert.ThrowsAsync<ArgumentException>(
			() => RedirectInspector.InspectAsync(uri, HttpMethod.Post)).
			ConfigureAwait(false);
	}

	private static async Task RespondAsync(
		TcpListener server,
		string expectedRequest,
		string status,
		string? location,
		CancellationToken cancellationToken)
	{
		using TcpClient connection = await server.AcceptTcpClientAsync(
			cancellationToken).ConfigureAwait(false);
		using NetworkStream stream = connection.GetStream();
		using StreamReader reader = new(stream, Encoding.ASCII);

		string? request = await reader.ReadLineAsync(cancellationToken).
			ConfigureAwait(false);
		Assert.That(request, Is.EqualTo($"{expectedRequest} HTTP/1.1"));

		string? header;
		do
		{
			header = await reader.ReadLineAsync(cancellationToken).
				ConfigureAwait(false);
			Assert.That(header, Does.Not.StartWith("Cookie:").IgnoreCase);
		}
		while (!string.IsNullOrEmpty(header));

		string response = $"HTTP/1.1 {status}\r\n";
		if (location != null)
		{
			response += $"Location: {location}\r\n";
		}

		response += "Set-Cookie: test=value; Path=/\r\n";
		response += "Connection: close\r\nContent-Length: 0\r\n\r\n";

		byte[] bytes = Encoding.ASCII.GetBytes(response);
		await stream.WriteAsync(bytes, cancellationToken).ConfigureAwait(false);
	}

	private static TcpListener StartServer()
	{
		TcpListener server = new(IPAddress.Loopback, 0);
		server.Start();

		return server;
	}
}
