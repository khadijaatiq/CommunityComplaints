using System.Net;
using System.Text.RegularExpressions;

namespace CommunityComplaints.IntegrationTests.Infrastructure;

/// <summary>
/// Helpers that make an HttpClient behave like a user filling in a form.
/// Every POST in this app is protected by [ValidateAntiForgeryToken], so a test must first load
/// the page, read the hidden __RequestVerificationToken field, and send it back with the form.
/// </summary>
public static partial class HttpClientFormExtensions
{
    [GeneratedRegex(@"<input[^>]*name=""__RequestVerificationToken""[^>]*value=""([^""]+)""")]
    private static partial Regex AntiForgeryTokenRegex();

    /// <summary>Reads the anti-forgery token from a page's HTML.</summary>
    public static string ExtractAntiForgeryToken(string html)
    {
        var match = AntiForgeryTokenRegex().Match(html);
        if (!match.Success)
            throw new InvalidOperationException("The page has no anti-forgery token. Is it a page with a <form method=\"post\">?");
        return match.Groups[1].Value;
    }

    /// <summary>
    /// Loads <paramref name="pageUrl"/>, then posts <paramref name="fields"/> to <paramref name="postUrl"/>
    /// (the same URL by default) together with the page's anti-forgery token.
    /// </summary>
    public static async Task<HttpResponseMessage> SubmitFormAsync(
        this HttpClient client, string pageUrl, Dictionary<string, string> fields, string? postUrl = null)
    {
        var page = await client.GetAsync(pageUrl);
        page.StatusCode.ShouldBe(HttpStatusCode.OK, $"GET {pageUrl} should show the form");
        var token = ExtractAntiForgeryToken(await page.Content.ReadAsStringAsync());

        var form = new Dictionary<string, string>(fields) { ["__RequestVerificationToken"] = token };
        return await client.PostAsync(postUrl ?? pageUrl, new FormUrlEncodedContent(form));
    }

    /// <summary>Asserts the response is a redirect whose target starts with <paramref name="path"/>.</summary>
    public static void ShouldRedirectTo(this HttpResponseMessage response, string path)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.Redirect, $"expected a redirect to {path}");
        response.Headers.Location.ShouldNotBeNull();
        response.Headers.Location!.OriginalString.ShouldStartWith(path, Case.Insensitive);
    }
}
