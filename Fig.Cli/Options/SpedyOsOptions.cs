using CommandLine;

namespace Fig.Cli.Options
{
    [Verb("spedy-os", HelpText = "Read a Spedy OS task (and optionally comment / change its status / assignee)")]
    public class SpedyOsOptions : BaseOptions
    {
        [Value(0, Required = true, HelpText = "Spedy OS task key (e.g. SUS-1958)")]
        public string Key { get; set; }

        [Option("comment", HelpText = "Add a comment to the task (markdown)")]
        public string Comment { get; set; }

        [Option("transition", HelpText = "Move the task to a status by name (e.g. \"Em andamento\")")]
        public string Transition { get; set; }

        [Option("assign", HelpText = "Assign the task to a user by e-mail")]
        public string Assign { get; set; }

        [Option("comments", HelpText = "Include the task comments in the output")]
        public bool Comments { get; set; }

        [Option("json", HelpText = "Output the task as JSON (key/title/description/status/assignee/company + comments)")]
        public bool Json { get; set; }
    }
}
