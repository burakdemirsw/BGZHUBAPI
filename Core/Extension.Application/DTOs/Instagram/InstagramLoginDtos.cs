namespace Extension.Application.DTOs.Instagram;

/// <param name="Url">Meta'nın bağlantı penceresinin adresi; panel tarayıcıyı buraya gönderir.</param>
public sealed record InstagramLoginStartResponse(string Url);

/// <summary>Meta'nın pencereden panele geri gönderdiği değerler (adresteki <c>code</c> ve <c>state</c>).</summary>
public sealed record CompleteInstagramLoginRequest(string Code, string State);
