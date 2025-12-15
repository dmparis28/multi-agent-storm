namespace AgentPlatform.Functions.Api;

using System.Net;
using System.Text.Json;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;
using AgentPlatform.Shared.Models;
using AgentPlatform.Shared.DTOs;

public class SkillFunctions
{
    private readonly ILogger<SkillFunctions> _logger;
    private static readonly List<AgentSkill> _skills = InitializeBuiltInSkills();
    private static readonly List<TechStack> _stacks = InitializeBuiltInStacks();

    public SkillFunctions(ILogger<SkillFunctions> logger)
    {
        _logger = logger;
    }

    private static List<AgentSkill> InitializeBuiltInSkills()
    {
        return new List<AgentSkill>
        {
            new AgentSkill
            {
                Id = "react",
                Name = "React",
                Description = "React.js frontend framework with hooks and functional components",
                Category = SkillCategory.Frontend,
                Technologies = new List<string> { "React", "JSX", "JavaScript", "TypeScript" },
                IsBuiltIn = true,
                PromptTemplate = "Use React with functional components and hooks. Use Tailwind CSS for styling."
            },
            new AgentSkill
            {
                Id = "vue",
                Name = "Vue.js",
                Description = "Vue.js progressive framework with Composition API",
                Category = SkillCategory.Frontend,
                Technologies = new List<string> { "Vue", "JavaScript", "TypeScript" },
                IsBuiltIn = true,
                PromptTemplate = "Use Vue 3 with Composition API and script setup. Use Tailwind CSS for styling."
            },
            new AgentSkill
            {
                Id = "nextjs",
                Name = "Next.js",
                Description = "Next.js React framework with SSR and App Router",
                Category = SkillCategory.Frontend,
                Technologies = new List<string> { "Next.js", "React", "TypeScript" },
                IsBuiltIn = true,
                PromptTemplate = "Use Next.js 14+ with App Router, Server Components, and TypeScript."
            },
            new AgentSkill
            {
                Id = "svelte",
                Name = "Svelte",
                Description = "Svelte compiler-based framework",
                Category = SkillCategory.Frontend,
                Technologies = new List<string> { "Svelte", "SvelteKit", "JavaScript" },
                IsBuiltIn = true,
                PromptTemplate = "Use Svelte with reactive declarations. Use Tailwind CSS for styling."
            },
            new AgentSkill
            {
                Id = "nodejs",
                Name = "Node.js/Express",
                Description = "Node.js with Express.js backend",
                Category = SkillCategory.Backend,
                Technologies = new List<string> { "Node.js", "Express", "JavaScript" },
                IsBuiltIn = true,
                PromptTemplate = "Use Express.js with middleware pattern. Include error handling and validation."
            },
            new AgentSkill
            {
                Id = "fastapi",
                Name = "Python FastAPI",
                Description = "FastAPI modern Python web framework",
                Category = SkillCategory.Backend,
                Technologies = new List<string> { "Python", "FastAPI", "Pydantic" },
                IsBuiltIn = true,
                PromptTemplate = "Use FastAPI with Pydantic models. Include async/await and type hints."
            },
            new AgentSkill
            {
                Id = "flask",
                Name = "Python Flask",
                Description = "Flask lightweight Python framework",
                Category = SkillCategory.Backend,
                Technologies = new List<string> { "Python", "Flask" },
                IsBuiltIn = true,
                PromptTemplate = "Use Flask with blueprints. Include Flask-SQLAlchemy for database."
            },
            new AgentSkill
            {
                Id = "dotnet",
                Name = ".NET/C#",
                Description = "ASP.NET Core with C#",
                Category = SkillCategory.Backend,
                Technologies = new List<string> { "C#", ".NET", "ASP.NET Core" },
                IsBuiltIn = true,
                PromptTemplate = "Use ASP.NET Core with minimal APIs or controllers. Include dependency injection."
            },
            new AgentSkill
            {
                Id = "go",
                Name = "Go/Gin",
                Description = "Go with Gin web framework",
                Category = SkillCategory.Backend,
                Technologies = new List<string> { "Go", "Gin" },
                IsBuiltIn = true,
                PromptTemplate = "Use Go with Gin framework. Include proper error handling and middleware."
            },
            new AgentSkill
            {
                Id = "postgres",
                Name = "PostgreSQL",
                Description = "PostgreSQL relational database",
                Category = SkillCategory.Database,
                Technologies = new List<string> { "PostgreSQL", "SQL" },
                IsBuiltIn = true,
                PromptTemplate = "Use PostgreSQL with proper schemas, indexes, and constraints."
            },
            new AgentSkill
            {
                Id = "mongodb",
                Name = "MongoDB",
                Description = "MongoDB NoSQL database",
                Category = SkillCategory.Database,
                Technologies = new List<string> { "MongoDB", "NoSQL" },
                IsBuiltIn = true,
                PromptTemplate = "Use MongoDB with proper schemas and indexes. Use aggregation pipeline when needed."
            },
            new AgentSkill
            {
                Id = "aws",
                Name = "AWS",
                Description = "Amazon Web Services cloud platform",
                Category = SkillCategory.Cloud,
                Technologies = new List<string> { "AWS", "Lambda", "S3", "DynamoDB", "API Gateway" },
                IsBuiltIn = true,
                PromptTemplate = "Use AWS serverless with Lambda, API Gateway, and DynamoDB."
            },
            new AgentSkill
            {
                Id = "azure",
                Name = "Azure",
                Description = "Microsoft Azure cloud platform",
                Category = SkillCategory.Cloud,
                Technologies = new List<string> { "Azure", "Functions", "CosmosDB", "Blob Storage" },
                IsBuiltIn = true,
                PromptTemplate = "Use Azure serverless with Functions, Cosmos DB, and Blob Storage."
            },
            new AgentSkill
            {
                Id = "docker",
                Name = "Docker",
                Description = "Container deployment with Docker",
                Category = SkillCategory.DevOps,
                Technologies = new List<string> { "Docker", "Docker Compose" },
                IsBuiltIn = true,
                PromptTemplate = "Include Dockerfile and docker-compose.yml. Use multi-stage builds."
            },
            new AgentSkill
            {
                Id = "kubernetes",
                Name = "Kubernetes",
                Description = "Container orchestration with K8s",
                Category = SkillCategory.DevOps,
                Technologies = new List<string> { "Kubernetes", "Helm" },
                IsBuiltIn = true,
                PromptTemplate = "Include Kubernetes manifests or Helm charts. Use proper resource limits."
            }
        };
    }

    private static List<TechStack> InitializeBuiltInStacks()
    {
        return new List<TechStack>
        {
            new TechStack
            {
                Id = "mern",
                Name = "MERN Stack",
                Description = "MongoDB, Express, React, Node.js",
                FrontendTech = new List<string> { "React", "Tailwind CSS" },
                BackendTech = new List<string> { "Node.js", "Express" },
                DatabaseTech = new List<string> { "MongoDB" },
                IsDefault = false,
                PromptContext = "Use MERN stack: React frontend with hooks, Express.js backend, MongoDB database."
            },
            new TechStack
            {
                Id = "mean",
                Name = "MEAN Stack",
                Description = "MongoDB, Express, Angular, Node.js",
                FrontendTech = new List<string> { "Angular" },
                BackendTech = new List<string> { "Node.js", "Express" },
                DatabaseTech = new List<string> { "MongoDB" },
                IsDefault = false,
                PromptContext = "Use MEAN stack: Angular frontend, Express.js backend, MongoDB database."
            },
            new TechStack
            {
                Id = "nextjs-prisma",
                Name = "Next.js + Prisma",
                Description = "Next.js with Prisma ORM and PostgreSQL",
                FrontendTech = new List<string> { "Next.js", "React", "Tailwind CSS" },
                BackendTech = new List<string> { "Next.js API Routes" },
                DatabaseTech = new List<string> { "PostgreSQL", "Prisma" },
                IsDefault = false,
                PromptContext = "Use Next.js 14 with App Router, Prisma ORM, and PostgreSQL."
            },
            new TechStack
            {
                Id = "python-fastapi",
                Name = "Python FastAPI + React",
                Description = "FastAPI backend with React frontend",
                FrontendTech = new List<string> { "React", "Vite", "Tailwind CSS" },
                BackendTech = new List<string> { "Python", "FastAPI" },
                DatabaseTech = new List<string> { "PostgreSQL", "SQLAlchemy" },
                IsDefault = false,
                PromptContext = "Use FastAPI backend with Pydantic, React frontend with Vite and Tailwind."
            },
            new TechStack
            {
                Id = "dotnet-blazor",
                Name = ".NET + Blazor",
                Description = "ASP.NET Core with Blazor WebAssembly",
                FrontendTech = new List<string> { "Blazor WASM", "MudBlazor" },
                BackendTech = new List<string> { "ASP.NET Core", "C#" },
                DatabaseTech = new List<string> { "SQL Server", "Entity Framework" },
                CloudTech = new List<string> { "Azure" },
                IsDefault = false,
                PromptContext = "Use .NET 8 with Blazor WASM frontend, ASP.NET Core backend, Entity Framework."
            },
            new TechStack
            {
                Id = "vanilla",
                Name = "Vanilla HTML/CSS/JS",
                Description = "Pure HTML, CSS, and JavaScript",
                FrontendTech = new List<string> { "HTML", "CSS", "JavaScript", "Tailwind CSS" },
                BackendTech = new List<string> { },
                DatabaseTech = new List<string> { },
                IsDefault = true,
                PromptContext = "Use vanilla HTML, CSS, and JavaScript with Tailwind CSS for styling. Output should render in browser immediately."
            }
        };
    }

    [Function("GetSkills")]
    public async Task<HttpResponseData> GetSkills(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "skills")] HttpRequestData req)
    {
        var category = req.Query["category"];
        var skills = _skills.AsEnumerable();
        
        if (!string.IsNullOrEmpty(category) && Enum.TryParse<SkillCategory>(category, true, out var cat))
        {
            skills = skills.Where(s => s.Category == cat);
        }

        var response = req.CreateResponse(HttpStatusCode.OK);
        await response.WriteAsJsonAsync(skills.Select(s => new SkillResponse
        {
            Id = s.Id,
            Name = s.Name,
            Description = s.Description,
            Category = s.Category,
            Technologies = s.Technologies,
            IsBuiltIn = s.IsBuiltIn
        }).ToList());
        return response;
    }

    [Function("GetTechStacks")]
    public async Task<HttpResponseData> GetTechStacks(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "techstacks")] HttpRequestData req)
    {
        var response = req.CreateResponse(HttpStatusCode.OK);
        await response.WriteAsJsonAsync(_stacks.Select(s => new TechStackResponse
        {
            Id = s.Id,
            Name = s.Name,
            Description = s.Description,
            FrontendTech = s.FrontendTech,
            BackendTech = s.BackendTech,
            DatabaseTech = s.DatabaseTech,
            CloudTech = s.CloudTech,
            IsDefault = s.IsDefault
        }).ToList());
        return response;
    }

    [Function("CreateSkill")]
    public async Task<HttpResponseData> CreateSkill(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "skills")] HttpRequestData req)
    {
        var body = await new StreamReader(req.Body).ReadToEndAsync();
        var request = JsonSerializer.Deserialize<CreateSkillRequest>(body, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

        if (request == null || string.IsNullOrEmpty(request.Name))
        {
            var badResponse = req.CreateResponse(HttpStatusCode.BadRequest);
            await badResponse.WriteAsJsonAsync(new { error = "Invalid skill data" });
            return badResponse;
        }

        var skill = new AgentSkill
        {
            Name = request.Name,
            Description = request.Description,
            Category = request.Category,
            Technologies = request.Technologies,
            PromptTemplate = request.PromptTemplate,
            ExampleCode = request.ExampleCode,
            IsBuiltIn = false
        };

        _skills.Add(skill);

        var response = req.CreateResponse(HttpStatusCode.Created);
        await response.WriteAsJsonAsync(new SkillResponse
        {
            Id = skill.Id,
            Name = skill.Name,
            Description = skill.Description,
            Category = skill.Category,
            Technologies = skill.Technologies,
            IsBuiltIn = skill.IsBuiltIn
        });
        return response;
    }
}
