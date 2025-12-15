# AI Agent Platform

Enterprise-grade multi-agent AI development platform built on Microsoft Azure with full C# stack.

## Architecture

```
┌─────────────────────────────────────────────────────────────────┐
│                    Azure Static Web Apps                         │
│                    (Blazor WASM Frontend)                        │
│                    + MudBlazor UI                                │
└─────────────────────────────────────────────────────────────────┘
                              │
                    ┌─────────┴─────────┐
                    ▼                   ▼
         ┌──────────────────┐  ┌──────────────────┐
         │   Azure SignalR   │  │   Azure AD B2C   │
         │   (Real-time)     │  │   (Auth/JWT)     │
         └──────────────────┘  └──────────────────┘
                    │
                    ▼
┌─────────────────────────────────────────────────────────────────┐
│                    Azure Functions (C#)                          │
│                    Consumption Plan (Cold Starts)                │
│  ┌──────────────────────────────────────────────────────────┐   │
│  │              Semantic Kernel Orchestrator                 │   │
│  │  ┌─────────┬─────────┬─────────┬─────────┬─────────┐    │   │
│  │  │ Triage  │Frontend │Backend  │ Arch    │Security │    │   │
│  │  │  Agent  │  Agent  │  Agent  │ Agent   │  Agent  │    │   │
│  │  ├─────────┼─────────┼─────────┼─────────┼─────────┤    │   │
│  │  │   QA    │   SRE   │Network  │ Debug   │  Docs   │    │   │
│  │  │  Agent  │  Agent  │  Agent  │ Agent   │ Agent   │    │   │
│  │  └─────────┴─────────┴─────────┴─────────┴─────────┘    │   │
│  │                    Project Management Agent               │   │
│  └──────────────────────────────────────────────────────────┘   │
└─────────────────────────────────────────────────────────────────┘
         │                    │                    │
         ▼                    ▼                    ▼
┌─────────────────┐ ┌─────────────────┐ ┌─────────────────┐
│   Cosmos DB     │ │  Azure OpenAI   │ │  Blob Storage   │
│  (Serverless)   │ │    (GPT-4)      │ │                 │
└─────────────────┘ └─────────────────┘ └─────────────────┘
```

## Tech Stack

| Layer | Technology |
|-------|------------|
| Frontend | Blazor WASM + MudBlazor |
| Hosting | Azure Static Web Apps (Free) |
| API | Azure Functions C# (Consumption - Cold Starts) |
| Auth | Azure AD B2C + JWT |
| AI Orchestration | Semantic Kernel |
| AI Models | Azure OpenAI (GPT-4, GPT-3.5) |
| Database | Cosmos DB (Serverless) |
| Storage | Azure Blob Storage |
| Real-time | Azure SignalR Service |
| IaC | Terraform |
| CI/CD | GitHub Actions |

## Budget Controls

| Type | Limit | Description |
|------|-------|-------------|
| Daily | $25 | Resets at midnight UTC |
| Monthly | $650 | Resets on 1st of month |
| Kill Switch | $20/hour | Emergency stop |

## 11 AI Agents

| Agent | Purpose |
|-------|---------|
| Triage | Routes tasks to appropriate agents |
| Frontend Dev | Blazor/UI development |
| Backend Dev | C#/API development |
| Architecture | System design |
| Security Audit | Vulnerability assessment |
| QA | Testing strategies |
| SRE | Infrastructure/deployment |
| Networking | Network configuration |
| Debug | Troubleshooting |
| Documentation | Technical writing |
| Project Management | Task coordination |

## API Endpoints

| Method | Endpoint | Description |
|--------|----------|-------------|
| POST | /api/tasks | Create task |
| GET | /api/tasks | List tasks |
| GET | /api/tasks/{id} | Get task |
| POST | /api/tasks/{id}/cancel | Cancel task |
| GET | /api/budget | Get budget status |
| GET | /api/budget/killswitch | Kill switch status |
| GET | /api/users/me | Get current user |
| POST | /api/users | Create user |
| PUT | /api/users/me | Update user |
| GET | /api/health | Health check |
| GET | /api/health/detailed | Detailed health |
| POST | /api/negotiate | SignalR negotiate |

## Quick Start

### Prerequisites

- .NET 8 SDK
- Azure CLI
- Terraform 1.5+
- Azure Functions Core Tools v4

### Local Development

```bash
# Clone and setup
git clone <repo-url>
cd ai-agent-platform

# Windows
.\scripts\setup.ps1

# Linux/Mac
./scripts/setup.sh

# Start API (terminal 1)
cd src/Backend/AgentPlatform.Functions
func start

# Start Frontend (terminal 2)
cd src/Frontend/AgentPlatform.Web
dotnet run
```

### Azure Deployment

```bash
# Login to Azure
az login

# Deploy infrastructure
cd infra/terraform/environments/dev
terraform init
terraform apply

# Deploy Functions
cd src/Backend/AgentPlatform.Functions
func azure functionapp publish func-agentplatform-dev
```

## License

MIT
