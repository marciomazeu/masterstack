using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

public class LinkedInService : ILinkedInService
{
    private readonly HttpClient _httpClient;
    private readonly IConfiguration _configuration;
    private readonly ILogger<LinkedInService> _logger;

    public LinkedInService(HttpClient httpClient, IConfiguration configuration, ILogger<LinkedInService> logger)
    {
        _httpClient = httpClient;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task<bool> SharePostAsync(string textContent, string articleUrl)
    {
        var accessToken = _configuration["LinkedIn:AccessToken"]?.Trim();
        var authorUrn = _configuration["LinkedIn:OrganizationUrn"]?.Trim();

        if (string.IsNullOrEmpty(accessToken) || string.IsNullOrEmpty(authorUrn))
        {
            _logger.LogWarning("Token do LinkedIn (LinkedIn:AccessToken) ou URN (LinkedIn:OrganizationUrn) não configurados.");
            return false;
        }

        // Garante que a URL não fica duplicada se o Controller já a tiver inserido no texto
        string finalCommentary = textContent.Contains(articleUrl, StringComparison.OrdinalIgnoreCase)
            ? textContent
            : $"{textContent}\n\n👉 {articleUrl}";

        var payload = new Dictionary<string, object>
        {
            ["author"] = authorUrn,
            ["lifecycleState"] = "PUBLISHED",
            ["specificContent"] = new Dictionary<string, object>
            {
                ["com.linkedin.ugc.ShareContent"] = new Dictionary<string, object>
                {
                    ["shareCommentary"] = new Dictionary<string, object>
                    {
                        ["text"] = finalCommentary
                    },
                    ["shareMediaCategory"] = "ARTICLE",
                    ["media"] = new[]
                    {
                        new Dictionary<string, object>
                        {
                            ["status"] = "READY",
                            ["originalUrl"] = articleUrl
                        }
                    }
                }
            },
            ["visibility"] = new Dictionary<string, object>
            {
                ["com.linkedin.ugc.MemberNetworkVisibility"] = "PUBLIC"
            }
        };

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.linkedin.com/v2/ugcPosts");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
            request.Headers.Add("X-Restli-Protocol-Version", "2.0.0");
            request.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");

            var response = await _httpClient.SendAsync(request);
            if (response.IsSuccessStatusCode)
            {
                _logger.LogInformation("Post publicado com sucesso no LinkedIn! URL: {ArticleUrl}", articleUrl);
                return true;
            }
            if (string.IsNullOrEmpty(accessToken) || string.IsNullOrEmpty(authorUrn))
            {
                _logger.LogWarning(
                    "Configuração LinkedIn incompleta -> HasToken: {HasToken}, HasUrn: {HasUrn}",
                    !string.IsNullOrEmpty(accessToken),
                    !string.IsNullOrEmpty(authorUrn));
                return false;
            }

            var errorResponse = await response.Content.ReadAsStringAsync();
            _logger.LogError("Erro ao publicar no LinkedIn. Status: {Status}, Resposta: {Error}", response.StatusCode, errorResponse);
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Exceção ao chamar a API do LinkedIn.");
            return false;
        }
    }
}