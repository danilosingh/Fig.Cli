using Fig.Cli.Helpers;
using Fig.Cli.Options;
using Newtonsoft.Json.Linq;
using System;
using System.Linq;
using System.Text;

namespace Fig.Cli.Commands
{
    public class SpedyOsCommand : Command<SpedyOsOptions>
    {
        public SpedyOsCommand(SpedyOsOptions opts, FigContext context) : base(opts, context)
        {
            EnsureConfiguration();
        }

        public override CommandResult Execute()
        {
            // Titulo, descricao e comentarios vem com acento; sem UTF-8 o console do Windows corrompe.
            Console.OutputEncoding = Encoding.UTF8;

            var token = Context.Options.SpedyOS;

            if (string.IsNullOrEmpty(token))
                throw new FigException("Spedy OS nao configurado. Defina a chave de API em SpedyOS no .fig/.conf (use fig set-option).");

            var client = new SpedyOsClient(Context.Options.SpedyOSBaseUrl, token);
            var task = client.GetTask(Options.Key);
            var comments = Options.Comments ? client.GetComments(Options.Key) : null;

            if (Options.Json)
            {
                var outJson = new JObject
                {
                    ["key"] = task["key"],
                    ["board"] = task["board"],
                    ["title"] = task["title"],
                    ["description"] = task["description"],
                    ["status"] = task["status"]?["name"],
                    ["priority"] = task["priority"],
                    ["assignee"] = PersonJson(task["assignee"]),
                    ["reporter"] = PersonJson(task["reporter"]),
                    ["company"] = CompanyJson(task["company"]),
                    ["tags"] = task["tags"],
                    ["fields"] = task["fields"],
                    ["dueAt"] = task["dueAt"],
                    ["createdAt"] = task["createdAt"],
                    ["completedAt"] = task["completedAt"]
                };

                if (comments != null)
                    outJson["comments"] = new JArray(comments.Select(c => new JObject
                    {
                        ["author"] = PersonJson(c["author"]),
                        ["createdAt"] = c["createdAt"],
                        ["body"] = c["body"]
                    }));

                // "{0}" pra nao tratar as chaves do JSON como format placeholders.
                WriteLine("{0}", outJson.ToString());
            }
            else
            {
                WriteLine("Key:         {0}", (string)task["key"]);
                WriteLine("Status:      {0}", (string)task["status"]?["name"]);
                WriteLine("Responsavel: {0}", Person(task["assignee"]));
                WriteLine("Relator:     {0}", Person(task["reporter"]));
                WriteLine("Empresa:     {0}", Company(task["company"]));
                WriteLine("Titulo:      {0}", (string)task["title"]);

                if (task["tags"] is JArray tags && tags.Any())
                    WriteLine("Tags:        {0}", string.Join(", ", tags.Select(t => t.Type == JTokenType.Object ? (string)t["name"] : (string)t)));

                if (task["fields"] is JContainer fields && fields.HasValues)
                    WriteLine("Campos:      {0}", fields.ToString(Newtonsoft.Json.Formatting.None));

                WriteBreakLine();
                var description = (string)task["description"];
                WriteLine("{0}", string.IsNullOrEmpty(description) ? "(sem descricao)" : description);

                if (comments != null)
                {
                    WriteBreakLine();
                    WriteLine("Comentarios ({0}):", comments.Count);

                    foreach (var c in comments)
                    {
                        WriteBreakLine();
                        WriteLine("--- {0} em {1}", Person(c["author"]), (string)c["createdAt"]);
                        WriteLine("{0}", (string)c["body"]);
                    }
                }
            }

            if (!string.IsNullOrEmpty(Options.Comment))
            {
                client.AddComment(Options.Key, Options.Comment);
                WriteLine("Comentario adicionado em {0}.", Options.Key);
            }

            if (!string.IsNullOrEmpty(Options.Transition))
            {
                var to = client.Transition(Options.Key, (string)task["board"], Options.Transition);
                WriteLine("Status de {0} -> {1}.", Options.Key, to);
            }

            if (!string.IsNullOrEmpty(Options.Assign))
            {
                client.Assign(Options.Key, Options.Assign);
                WriteLine("{0} atribuida a {1}.", Options.Key, Options.Assign);
            }

            // Sem "Completed." no fim: o comando ja imprimiu tudo (e mantem o --json limpo).
            return Ok(null);
        }

        private static string Person(JToken person)
        {
            if (person == null || person.Type == JTokenType.Null)
                return "(ninguem)";

            var name = (string)person["name"];
            var email = (string)person["email"];
            return string.IsNullOrEmpty(email) ? name : $"{name} <{email}>";
        }

        private static JToken PersonJson(JToken person)
        {
            if (person == null || person.Type == JTokenType.Null)
                return JValue.CreateNull();

            return new JObject { ["name"] = person["name"], ["email"] = person["email"], ["kind"] = person["kind"] };
        }

        // externalAccountId = tenantid da conta no Spedy.
        private static string Company(JToken company)
        {
            if (company == null || company.Type == JTokenType.Null)
                return "(sem empresa)";

            var tenant = (string)company["externalAccountId"];
            return string.IsNullOrEmpty(tenant) ? (string)company["name"] : $"{(string)company["name"]} (tenant {tenant})";
        }

        private static JToken CompanyJson(JToken company)
        {
            if (company == null || company.Type == JTokenType.Null)
                return JValue.CreateNull();

            return new JObject { ["name"] = company["name"], ["tenantId"] = company["externalAccountId"] };
        }
    }
}
