\# ZioNet Homework 1 - Tool Calling



\## Task 1 - C#



Folder: `ToolCallingDemo`



Implements:

\- Mocked tools:

&#x20; - get\_weather(city)

&#x20; - calculator(expr)

&#x20; - get\_current\_time(timezone)

\- Tool-calling loop

\- Multiple sequential tool calls

\- Structured JSON output schema

\- Final response parsed into C# records

\- Console logs for every iteration



Run:



```powershell

cd ToolCallingDemo

$env:OPENAI\_API\_KEY="YOUR\_API\_KEY"

dotnet run

