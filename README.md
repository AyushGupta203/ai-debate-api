# ⚖️ AI Debate Arena – Multi-Agent AI Decision Helper

An end-to-end AI decision-support application built using **ASP.NET Core** and **React**, where multiple AI agents (PRO, CON, CRITIC, and ADVISOR) analyze a user's question from different perspectives to help them make more informed decisions.

## 🚀 Tech Stack

- **Backend:** ASP.NET Core Web API (.NET 10)
- **Frontend:** React, Vite, JavaScript, CSS
- **Database:** PostgreSQL (AWS RDS) with Entity Framework Core
- **Authentication:** JWT Authentication, BCrypt password hashing
- **AI Integration:** Groq API, OpenRouter API
- **Web Search:** Tavily API for evidence-based analysis
- **Architecture:** Layered Architecture, Strategy Pattern (Smart AI Router)
- **Containerization:** Docker
- **Testing:** xUnit
- **Tools:** Swagger UI, Git, AWS

## ✨ Features

- **Multi-Agent Analysis:** PRO and CON agents independently analyze opposing perspectives, followed by a CRITIC that evaluates arguments and evidence, and an ADVISOR that delivers the final decision-oriented analysis.
- **Parallel Execution:** PRO and CON agents execute concurrently using `Task.WhenAll`.
- **Smart AI Routing:** Routes AI requests across supported LLM providers.
- **Evidence-Based Critic:** Uses Tavily web search to gather relevant information to evaluate claims and arguments.
- **Decision Advisor:** Provides a balanced recommendation, confidence score out of 10, reasoning, and disclaimer.
- **Structured Summarization:** Separates detailed arguments from concise summaries for easier reading.
- **Data Persistence:** Stores users, debates, turns, and verdicts in PostgreSQL using Entity Framework Core.
- **Authentication & Security:** JWT-based authentication, BCrypt password hashing, and API rate limiting.
- **Dockerized Backend:** Containerized ASP.NET Core API for deployment.
- **React Frontend:** Interactive interface for submitting questions and viewing multi-agent analysis.

## 📡 API Endpoints

### Create a Debate
`POST /api/Debate`

**Request Body:**

```json
{
  "question": "Is remote work better than office work?"
}
```

### Authentication

- User registration and login endpoints.
- Authenticated users can access the debate functionality using JWT tokens.

## 🛠️ Running Locally

### Backend

1. Clone the repository.
2. Navigate to `AIDebate.Api`.
3. Configure required secrets using .NET User Secrets or environment variables.
4. Build and run the API.

### Frontend

1. Navigate to `AIDebate.Api/frontend`.
2. Install dependencies using `npm install`.
3. Start the development server using `npm run dev`.

## 🐳 Docker

The backend is containerized using Docker. Configuration values such as database credentials, API keys, and JWT secrets are supplied through environment variables at runtime rather than baked into the image.
