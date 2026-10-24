using System.Text.Json;
using System.Text;

Console.InputEncoding = new UTF8Encoding(false);
Console.OutputEncoding = new UTF8Encoding(false);
var cliArgs = Environment.GetCommandLineArgs().Skip(1).ToArray();
await File.WriteAllTextAsync(Path.Combine(AppContext.BaseDirectory, "fake.pid"), Environment.ProcessId.ToString());
var input = await Console.In.ReadToEndAsync();
await File.WriteAllTextAsync(Path.Combine(AppContext.BaseDirectory, "fake.stdin.json"), JsonSerializer.Serialize(input));

if (cliArgs.Contains("features", StringComparer.Ordinal))
{
    Console.WriteLine("shell_tool\nbrowser_use\n");
    return;
}

if (cliArgs.Contains("--help", StringComparer.Ordinal) && cliArgs.Contains("exec", StringComparer.Ordinal))
{
    Console.WriteLine("--json\n--skip-git-repo-check\n--ephemeral\n--ignore-rules\n--sandbox\n--cd\n--config\n--disable");
    return;
}

var modelFlag = cliArgs.Contains("--model", StringComparer.Ordinal) ? "--model" : "-m";
var modelIndex = Array.IndexOf(cliArgs, modelFlag);
var model = modelIndex >= 0 && modelIndex + 1 < cliArgs.Length ? cliArgs[modelIndex + 1] : "";
if (model == "hang")
{
    await File.WriteAllTextAsync(Path.Combine(AppContext.BaseDirectory, "hang-ready"), "ready");
    await Task.Delay(Timeout.Infinite);
}
if (model == "fail")
{
    Console.Error.WriteLine("authentication failed");
    Environment.Exit(3);
}
if (model == "malformed")
{
    Console.WriteLine("not-json");
    return;
}

var systemPromptPresent = cliArgs.Contains("SYSTEM_MARKER", StringComparer.Ordinal) ||
                          cliArgs.Any(arg => arg.Contains("SYSTEM_MARKER", StringComparison.Ordinal));
var instructions = cliArgs.FirstOrDefault(arg => arg.StartsWith("model_instructions_file=", StringComparison.Ordinal));
if (instructions is not null)
{
    var fileName = instructions.Split('=', 2)[1].Trim('"', '\'');
    try { systemPromptPresent = File.ReadAllText(Path.Combine(Environment.CurrentDirectory, fileName)).Contains("SYSTEM_MARKER", StringComparison.Ordinal); }
    catch (IOException) { systemPromptPresent = false; }
}
var response = input.Contains("你好 👋 café", StringComparison.Ordinal) && systemPromptPresent
    ? "Matched Unicode input."
    : $"Input Unicode={input.Contains("你好 👋 café", StringComparison.Ordinal)}; system prompt={systemPromptPresent}.";
if (cliArgs.Contains("exec", StringComparer.Ordinal))
{
    Console.WriteLine(JsonSerializer.Serialize(new { type = "item.completed", item = new { type = "agent_message", text = response } }));
}
else
{
    Console.WriteLine(JsonSerializer.Serialize(new
    {
        type = "stream_event",
        @event = new { type = "content_block_delta", delta = new { type = "text_delta", text = response } }
    }));
}
