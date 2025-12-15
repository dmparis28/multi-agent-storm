namespace AgentPlatform.Core.Services;

using AgentPlatform.Shared.Models;
using System.Text.RegularExpressions;

public interface IFileParserService
{
    List<ProjectFile> ParseFilesFromResponse(string response, AgentType agent);
    string GetLanguageFromPath(string path);
}

public class FileParserService : IFileParserService
{
    // Regex to match file markers: // FILE: path/to/file.ext
    private static readonly Regex FileMarkerRegex = new(
        @"//\s*FILE:\s*([^\n\r]+?)[\n\r]+([\s\S]*?)(?=//\s*FILE:|$)",
        RegexOptions.Compiled | RegexOptions.Multiline
    );

    // Regex to match code blocks with language: ```language ... ```
    private static readonly Regex CodeBlockRegex = new(
        @"```(\w+)?\s*\n([\s\S]*?)```",
        RegexOptions.Compiled | RegexOptions.Multiline
    );

    public List<ProjectFile> ParseFilesFromResponse(string response, AgentType agent)
    {
        var files = new List<ProjectFile>();

        // First try to parse using // FILE: markers
        var fileMatches = FileMarkerRegex.Matches(response);
        
        foreach (Match match in fileMatches)
        {
            var path = match.Groups[1].Value.Trim();
            var content = match.Groups[2].Value.Trim();
            
            // Clean up the content - remove code block markers if present
            content = CleanContent(content);
            
            if (!string.IsNullOrWhiteSpace(path) && !string.IsNullOrWhiteSpace(content))
            {
                var fileName = Path.GetFileName(path);
                var language = GetLanguageFromPath(path);
                
                files.Add(new ProjectFile
                {
                    Path = NormalizePath(path),
                    Name = fileName,
                    Content = content,
                    Language = language,
                    CreatedBy = agent,
                    LastModifiedBy = agent
                });
            }
        }

        // If no file markers found, try to extract from code blocks
        if (files.Count == 0)
        {
            files = ParseFromCodeBlocks(response, agent);
        }

        return files;
    }

    private List<ProjectFile> ParseFromCodeBlocks(string response, AgentType agent)
    {
        var files = new List<ProjectFile>();
        var codeMatches = CodeBlockRegex.Matches(response);
        var fileIndex = 1;

        foreach (Match match in codeMatches)
        {
            var language = match.Groups[1].Value.ToLower();
            var content = match.Groups[2].Value.Trim();

            if (string.IsNullOrWhiteSpace(content)) continue;

            var (path, lang) = InferPathAndLanguage(language, content, fileIndex);
            
            files.Add(new ProjectFile
            {
                Path = path,
                Name = Path.GetFileName(path),
                Content = content,
                Language = lang,
                CreatedBy = agent,
                LastModifiedBy = agent
            });

            fileIndex++;
        }

        return files;
    }

    private (string path, string language) InferPathAndLanguage(string codeBlockLang, string content, int index)
    {
        return codeBlockLang switch
        {
            "html" => (index == 1 ? "index.html" : $"pages/page{index}.html", "html"),
            "css" => ($"css/styles{(index == 1 ? "" : index.ToString())}.css", "css"),
            "javascript" or "js" => ($"js/script{(index == 1 ? "" : index.ToString())}.js", "javascript"),
            "typescript" or "ts" => ($"src/index{(index == 1 ? "" : index.ToString())}.ts", "typescript"),
            "jsx" => InferReactPath(content, index),
            "tsx" => InferReactPath(content, index, true),
            "vue" => InferVuePath(content, index),
            "svelte" => ($"src/components/Component{index}.svelte", "svelte"),
            "python" or "py" => ($"src/{InferPythonFileName(content, index)}", "python"),
            "csharp" or "cs" => ($"src/{InferCSharpFileName(content, index)}", "csharp"),
            "json" => (content.Contains("\"dependencies\"") ? "package.json" : $"data{index}.json", "json"),
            "yaml" or "yml" => ($"config{index}.yml", "yaml"),
            "terraform" or "tf" or "hcl" => ($"infra/terraform/main{(index == 1 ? "" : index.ToString())}.tf", "terraform"),
            "dockerfile" => ("Dockerfile", "dockerfile"),
            "markdown" or "md" => (index == 1 ? "README.md" : $"docs/doc{index}.md", "markdown"),
            _ => ($"file{index}.txt", "plaintext")
        };
    }

    private (string path, string language) InferReactPath(string content, int index, bool typescript = false)
    {
        var ext = typescript ? "tsx" : "jsx";
        var lang = typescript ? "typescript" : "javascript";

        // Try to extract component name
        var componentMatch = Regex.Match(content, @"(?:function|const|class)\s+(\w+)");
        if (componentMatch.Success)
        {
            var name = componentMatch.Groups[1].Value;
            if (name == "App") return ($"src/App.{ext}", lang);
            return ($"src/components/{name}.{ext}", lang);
        }

        return index == 1 ? ($"src/App.{ext}", lang) : ($"src/components/Component{index}.{ext}", lang);
    }

    private (string path, string language) InferVuePath(string content, int index)
    {
        // Try to extract component name from filename comment or script
        var nameMatch = Regex.Match(content, @"name:\s*['""](\w+)['""]");
        if (nameMatch.Success)
        {
            var name = nameMatch.Groups[1].Value;
            return ($"src/components/{name}.vue", "vue");
        }

        return index == 1 ? ("src/App.vue", "vue") : ($"src/components/Component{index}.vue", "vue");
    }

    private string InferPythonFileName(string content, int index)
    {
        if (content.Contains("FastAPI()") || content.Contains("app = ")) return "main.py";
        if (content.Contains("class") && content.Contains("BaseModel")) return $"models/model{index}.py";
        if (content.Contains("@router") || content.Contains("APIRouter")) return $"routes/route{index}.py";
        return $"module{index}.py";
    }

    private string InferCSharpFileName(string content, int index)
    {
        var classMatch = Regex.Match(content, @"class\s+(\w+)");
        if (classMatch.Success)
        {
            return $"{classMatch.Groups[1].Value}.cs";
        }
        return $"Class{index}.cs";
    }

    private string CleanContent(string content)
    {
        // Remove leading/trailing code block markers
        content = Regex.Replace(content, @"^```\w*\s*\n?", "");
        content = Regex.Replace(content, @"\n?```\s*$", "");
        return content.Trim();
    }

    private string NormalizePath(string path)
    {
        // Remove leading ./ or /
        path = path.TrimStart('.', '/', '\\');
        // Normalize slashes
        path = path.Replace('\\', '/');
        return path;
    }

    public string GetLanguageFromPath(string path)
    {
        var ext = Path.GetExtension(path).ToLower();
        return ext switch
        {
            ".html" or ".htm" => "html",
            ".css" => "css",
            ".js" => "javascript",
            ".ts" => "typescript",
            ".jsx" => "javascript",
            ".tsx" => "typescript",
            ".vue" => "vue",
            ".svelte" => "svelte",
            ".py" => "python",
            ".cs" => "csharp",
            ".json" => "json",
            ".yaml" or ".yml" => "yaml",
            ".tf" => "terraform",
            ".md" => "markdown",
            ".sql" => "sql",
            ".sh" or ".bash" => "bash",
            ".ps1" => "powershell",
            ".xml" => "xml",
            ".razor" => "razor",
            ".dockerfile" => "dockerfile",
            _ when path.ToLower().Contains("dockerfile") => "dockerfile",
            _ => "plaintext"
        };
    }
}
