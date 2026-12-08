using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;

namespace Fig.Cli.Helpers
{
    // Cliente minimo da API do Spedy OS (v1). Auth Bearer = chave de API do dev.
    // A chave e lida do .fig/.conf e nunca e impressa.
    public class SpedyOsClient
    {
        public const string DefaultBaseUrl = "https://os.spedy.com.br";

        private readonly HttpClient http;
        private readonly string apiUrl;

        public SpedyOsClient(string baseUrl, string token)
        {
            apiUrl = (string.IsNullOrWhiteSpace(baseUrl) ? DefaultBaseUrl : baseUrl).TrimEnd('/') + "/api/v1";
            http = new HttpClient();
            http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        }

        public JObject GetTask(string key)
        {
            var resp = http.GetAsync($"{apiUrl}/tasks/{Uri.EscapeDataString(key)}").Result;
            EnsureSuccess(resp, $"ler a tarefa {key}");
            return (JObject)Parse(resp)["task"];
        }

        // Pagina por nextCursor ate trazer todos os comentarios.
        public List<JObject> GetComments(string key)
        {
            var items = new List<JObject>();
            string cursor = null;

            do
            {
                var url = $"{apiUrl}/tasks/{Uri.EscapeDataString(key)}/comments?limit=100"
                    + (cursor == null ? "" : "&cursor=" + Uri.EscapeDataString(cursor));
                var resp = http.GetAsync(url).Result;
                EnsureSuccess(resp, $"ler os comentarios de {key}");

                var root = Parse(resp);
                items.AddRange((root["items"] as JArray ?? new JArray()).OfType<JObject>());
                cursor = (string)root["nextCursor"];
            }
            while (!string.IsNullOrEmpty(cursor));

            return items;
        }

        public void AddComment(string key, string body)
        {
            var payload = new JObject { ["body"] = body };
            var content = new StringContent(payload.ToString(), Encoding.UTF8, "application/json");
            var resp = http.PostAsync($"{apiUrl}/tasks/{Uri.EscapeDataString(key)}/comments", content).Result;
            EnsureSuccess(resp, $"comentar na tarefa {key}");
        }

        // Muda o status pelo NOME. Resolve o nome exato nos status do quadro (case-insensitive,
        // exato ou contido) porque a API so aceita o nome exato. Retorna o nome aplicado.
        public string Transition(string key, string boardKey, string statusName)
        {
            var statuses = GetBoardStatuses(boardKey);
            var match = statuses.FirstOrDefault(s => string.Equals(s, statusName, StringComparison.OrdinalIgnoreCase))
                ?? statuses.FirstOrDefault(s => s.IndexOf(statusName, StringComparison.OrdinalIgnoreCase) >= 0);

            if (match == null)
            {
                var available = string.Join(", ", statuses.Select(s => $"\"{s}\""));
                throw new FigException($"Status '{statusName}' nao existe no quadro {boardKey}. Disponiveis: {available}");
            }

            Patch(key, new JObject { ["status"] = match }, $"mudar o status de {key}");
            return match;
        }

        public void Assign(string key, string email)
        {
            Patch(key, new JObject { ["assignee"] = email }, $"atribuir {key}");
        }

        private List<string> GetBoardStatuses(string boardKey)
        {
            var resp = http.GetAsync($"{apiUrl}/boards").Result;
            EnsureSuccess(resp, "listar os quadros");

            var board = (Parse(resp)["items"] as JArray ?? new JArray())
                .FirstOrDefault(b => string.Equals((string)b["key"], boardKey, StringComparison.OrdinalIgnoreCase));

            if (board == null)
                throw new FigException($"Quadro {boardKey} nao encontrado.");

            return (board["columns"] as JArray ?? new JArray())
                .SelectMany(c => c["statuses"] as JArray ?? new JArray())
                .Select(s => (string)s["name"])
                .Where(s => !string.IsNullOrEmpty(s))
                .ToList();
        }

        // Datas ficam como string ISO (sem DateParseHandling.None a Newtonsoft reformata pela cultura).
        private static JObject Parse(HttpResponseMessage resp)
        {
            var settings = new JsonSerializerSettings { DateParseHandling = DateParseHandling.None };
            return JsonConvert.DeserializeObject<JObject>(resp.Content.ReadAsStringAsync().Result, settings);
        }

        private void Patch(string key, JObject payload, string action)
        {
            var request = new HttpRequestMessage(new HttpMethod("PATCH"), $"{apiUrl}/tasks/{Uri.EscapeDataString(key)}")
            {
                Content = new StringContent(payload.ToString(), Encoding.UTF8, "application/json")
            };
            var resp = http.SendAsync(request).Result;
            EnsureSuccess(resp, action);
        }

        private static void EnsureSuccess(HttpResponseMessage resp, string action)
        {
            if (resp.IsSuccessStatusCode)
                return;

            var body = resp.Content.ReadAsStringAsync().Result;

            if (body != null && body.Length > 300)
                body = body.Substring(0, 300) + "...";

            throw new FigException($"Falha ao {action}: HTTP {(int)resp.StatusCode}. {body}");
        }
    }
}
