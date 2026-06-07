# ZioNet Homework 1 — Tool Calling

| Task | Folder | Stack |
|------|--------|-------|
| **Task 1** | [`ToolCallingDemo`](ToolCallingDemo/) | C# — manual loop + OpenAI Responses API |
| **Task 2** | [`LangGraphToolCallingDemo`](LangGraphToolCallingDemo/) | Python — LangGraph agent |

Both use the same mocked tools: `get_weather`, `calculator`, `get_current_time`.

## Setup

1. Get an API key + billing at [platform.openai.com](https://platform.openai.com)
2. Set the key:

```powershell
$env:OPENAI_API_KEY="YOUR_API_KEY"
```

## Run

**Task 1 (C#)**
```powershell
cd ToolCallingDemo
dotnet run
```

**Task 2 (Python)**
```powershell
cd LangGraphToolCallingDemo
pip install langgraph langchain-openai pydantic
python main.py
```

## Tools used to build this

- **OpenAI Platform** — API calls to `gpt-4o-mini` (same model family as ChatGPT)
- **ChatGPT** — helped understand the Responses API, structured output, and debugging
- **Cursor** — wrote/refactored code, explained the loop, fixed bugs (Agent + Ask mode)
