# Task 2 — LangGraphToolCallingDemo (Python)

Same assignment using **LangGraph** + LangChain (`gpt-4o-mini`). LangGraph handles the tool loop instead of a manual `while`.

**Features:** 3 mocked tools, sequential calls, Pydantic structured output, stream logs.

## Run

```powershell
$env:OPENAI_API_KEY="YOUR_API_KEY"
pip install langgraph langchain-openai pydantic
python main.py
```

**Main file:** `main.py`
