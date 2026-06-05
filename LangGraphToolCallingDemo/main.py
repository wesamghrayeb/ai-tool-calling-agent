import json
from typing import Literal, List
from pydantic import BaseModel, Field

from langchain_core.tools import tool
from langgraph.prebuilt import create_react_agent


# -----------------------------
# Structured output schema
# -----------------------------

class ToolResult(BaseModel):
    tool_name: Literal["get_weather", "calculator", "get_current_time"]
    input_json: str
    output_json: str


class FinalResponse(BaseModel):
    answer: str
    tool_results: List[ToolResult]
    summary: str
    confidence: float = Field(ge=0, le=1)


# -----------------------------
# Mocked tools
# -----------------------------

@tool
def get_weather(city: str) -> str:
    """Get mocked weather information for a city."""
    result = {
        "city": city,
        "temperature_c": 24,
        "condition": "Sunny",
        "humidity_percent": 40,
        "source": "mock"
    }

    print("\n[TOOL EXECUTED] get_weather")
    print("Input:", json.dumps({"city": city}))
    print("Output:", json.dumps(result))

    return json.dumps(result)


@tool
def calculator(expr: str) -> str:
    """Calculate a simple mocked math expression."""
    # For homework safety, only supporting the exact demo expression.
    if expr.replace(" ", "") == "25*4+10":
        result_value = 110
    else:
        result_value = "unsupported_mock_expression"

    result = {
        "expr": expr,
        "result": result_value,
        "source": "mock"
    }

    print("\n[TOOL EXECUTED] calculator")
    print("Input:", json.dumps({"expr": expr}))
    print("Output:", json.dumps(result))

    return json.dumps(result)


@tool
def get_current_time(timezone: str) -> str:
    """Get mocked current time for a timezone."""
    result = {
        "timezone": timezone,
        "current_time": "2026-06-04T12:00:00+03:00",
        "source": "mock"
    }

    print("\n[TOOL EXECUTED] get_current_time")
    print("Input:", json.dumps({"timezone": timezone}))
    print("Output:", json.dumps(result))

    return json.dumps(result)


# -----------------------------
# LangGraph agent
# -----------------------------

tools = [
    get_weather,
    calculator,
    get_current_time
]

system_prompt = """
You are a helpful assistant.

You must use the provided tools to answer the user.

Important:
- Call the tools sequentially.
- Use only one tool call per assistant turn.
- First call get_weather.
- Then call calculator.
- Then call get_current_time.
- Do not invent tool results.
- The final answer must match the structured response schema.
"""

graph = create_react_agent(
    model="openai:gpt-4o-mini",
    tools=tools,
    prompt=system_prompt,
    response_format=FinalResponse,
    debug=False
)


# -----------------------------
# Run and log every iteration
# -----------------------------

user_prompt = """
What is the weather in Tel Aviv,
calculate 25 * 4 + 10,
and tell me the current time in Asia/Jerusalem.
"""

inputs = {
    "messages": [
        {
            "role": "user",
            "content": user_prompt
        }
    ]
}

print("Starting LangGraph tool-calling run...")

last_state = None
iteration = 1

for state in graph.stream(inputs, stream_mode="values"):
    last_state = state

    print()
    print(f"========== LANGGRAPH ITERATION {iteration} ==========")

    messages = state.get("messages", [])

    if messages:
        last_message = messages[-1]
        print("Last message type:", type(last_message).__name__)

        content = getattr(last_message, "content", None)
        tool_calls = getattr(last_message, "tool_calls", None)

        if content:
            print("Content:", content)

        if tool_calls:
            print("Tool calls:", tool_calls)

    if "structured_response" in state:
        print("Structured response generated.")

    iteration += 1


# -----------------------------
# Final structured output
# -----------------------------

if last_state is None:
    raise Exception("No LangGraph state returned.")

structured = last_state.get("structured_response")

if structured is None:
    raise Exception("No structured_response found.")

print()
print("FINAL PARSED STRUCTURED OUTPUT:")
print(structured.model_dump_json(indent=2))