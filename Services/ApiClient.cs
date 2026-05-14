// Services/ApiClient.cs
// Hook Parring v2 — HTTP API Client

using System;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using HookParringApp.Models;

namespace HookParringApp.Services
{
    public sealed class ApiClient : IDisposable
    {
        private readonly HttpClient _http;

        private static readonly JsonSerializerOptions _opts = new()
        {
            WriteIndented          = false,
            PropertyNamingPolicy   = null,
            DefaultIgnoreCondition = JsonIgnoreCondition.Never
        };

        private static readonly JsonSerializerOptions _prettyOpts = new()
        {
            WriteIndented        = true,
            PropertyNamingPolicy = null
        };

        public ApiClient()
        {
            var handler = new HttpClientHandler
            {
                // ยอมรับ self-signed certificate (localhost dev)
                ServerCertificateCustomValidationCallback =
                    HttpClientHandler.DangerousAcceptAnyServerCertificateValidator
            };
            _http = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(10) };
            _http.DefaultRequestHeaders.Add("Accept", "application/json");
        }

        public async Task<ApiResult> SendAsync(string url, MeasurementPayload payload)
        {
            try
            {
                var json    = JsonSerializer.Serialize(payload, _opts);
                var content = new StringContent(json, Encoding.UTF8, "application/json");
                var resp    = await _http.PostAsync(url, content).ConfigureAwait(false);
                var body    = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);

                return new ApiResult
                {
                    Success  = resp.IsSuccessStatusCode,
                    HttpCode = (int)resp.StatusCode,
                    Message  = $"[{(int)resp.StatusCode}] {body}"
                };
            }
            catch (TaskCanceledException)
            {
                return Err(0, "Timeout (10 s)");
            }
            catch (HttpRequestException ex)
            {
                return Err(0, $"HTTP: {ex.Message}");
            }
            catch (Exception ex)
            {
                return Err(0, $"Exception: {ex.Message}");
            }
        }

        public static string ToPrettyJson(MeasurementPayload p) =>
            JsonSerializer.Serialize(p, _prettyOpts);

        private static ApiResult Err(int code, string msg) =>
            new() { Success = false, HttpCode = code, Message = msg };

        public void Dispose() => _http.Dispose();
    }
}
