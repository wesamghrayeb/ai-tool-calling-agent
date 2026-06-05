using System.Data;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

public record ToolResult(
    string tool_name,
    string input_json,
    string output_json
);

public record FinalResponse(
    string answer,
    List<ToolResult> tool_results,
    string summary,
    double confidence
);

class Program
{
    private static readonly HttpClient http = new HttpClient();

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    static async Task Main()
    {
        string? apiKey = Environment.GetEnvironmentVariable("OPENAI_API_KEY");

        if (string.IsNullOrWhiteSpace(apiKey))
        {
            Console.WriteLine("Missing OPENAI_API_KEY environment variable.");
            return;
        }

        http.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", apiKey);

        string userPrompt =
            "What is the weather in Tel Aviv, calculate 25 * 4 + 10, and tell me the current time in Asia/Jerusalem.";

        FinalResponse result = await RunAgent(userPrompt);

        Console.WriteLine();
        Console.WriteLine("FINAL PARSED STRUCTURED OUTPUT:");
        Console.WriteLine(JsonSerializer.Serialize(result, JsonOptions));
    }

    static async Task<FinalResponse> RunAgent(string userPrompt)
    {
        JsonArray input = new JsonArray
        {
            new JsonObject
            {
                ["role"] = "user",
                ["content"] = userPrompt
            }
        };

        JsonObject response = await CreateResponse(input);

        int iteration = 1;

        while (true)
        {
            Console.WriteLine();
            Console.WriteLine($"========== ITERATION {iteration} ==========");

            JsonArray output = response["output"]?.AsArray()
                ?? throw new Exception("Response does not contain output array.");

            List<JsonObject> toolCalls = output
                .Where(item => item?["type"]?.GetValue<string>() == "function_call")
                .Select(item => item!.AsObject())
                .ToList();

            if (toolCalls.Count == 0)
            {
                Console.WriteLine("No tool calls requested. Final response received.");
                break;
            }

            foreach (JsonNode? item in output)
            {
                input.Add(item!.DeepClone());
            }

            foreach (JsonObject toolCall in toolCalls)
            {
                string toolName = toolCall["name"]!.GetValue<string>();
                string callId = toolCall["call_id"]!.GetValue<string>();
                string argumentsJson = toolCall["arguments"]!.GetValue<string>();

                JsonObject arguments =
                    JsonNode.Parse(argumentsJson)?.AsObject()
                    ?? new JsonObject();

                Console.WriteLine($"Tool requested: {toolName}");
                Console.WriteLine($"Tool input: {argumentsJson}");

                string toolOutputJson = CallTool(toolName, arguments);

                Console.WriteLine($"Tool output: {toolOutputJson}");

                input.Add(new JsonObject
                {
                    ["type"] = "function_call_output",
                    ["call_id"] = callId,
                    ["output"] = toolOutputJson
                });
            }

            response = await CreateResponse(input);
            iteration++;
        }

        string finalJsonText = ExtractOutputText(response);

        FinalResponse? parsed = JsonSerializer.Deserialize<FinalResponse>(
            finalJsonText,
            JsonOptions
        );

        if (parsed == null)
        {
            throw new Exception("Could not parse final structured response.");
        }

        return parsed;
    }

    static async Task<JsonObject> CreateResponse(JsonArray input)
    {
        string model = Environment.GetEnvironmentVariable("OPENAI_MODEL")
            ?? "gpt-4o-mini";

        JsonObject requestBody = new JsonObject
        {
            ["model"] = model,

            ["instructions"] =
                "You are a helpful assistant. " +
                "Use the provided tools when needed. " +
                "For this task, call tools sequentially and use only one tool call per assistant turn. " +
                "First call get_weather, then calculator, then get_current_time when the user asks for all three. " +
                "After all tool calls are completed, return only the final structured JSON response. " +
                "Do not invent tool results.",

            ["input"] = input.DeepClone(),

            ["tools"] = BuildTools(),

            ["tool_choice"] = "auto",

            ["text"] = new JsonObject
            {
                ["format"] = BuildStructuredOutputSchema()
            }
        };

        string json = requestBody.ToJsonString();

        using StringContent content = new StringContent(
            json,
            Encoding.UTF8,
            "application/json"
        );

        using HttpResponseMessage httpResponse = await http.PostAsync(
            "https://api.openai.com/v1/responses",
            content
        );

        string responseText = await httpResponse.Content.ReadAsStringAsync();

        if (!httpResponse.IsSuccessStatusCode)
        {
            if ((int)httpResponse.StatusCode == 429 &&
                responseText.Contains("insufficient_quota"))
            {
                Console.WriteLine("OpenAI API quota error.");
                Console.WriteLine("Your code is OK, but your API account has no available credits.");
                Console.WriteLine("Add billing/credits in the OpenAI Platform, then run again.");
                Environment.Exit(1);
            }

            throw new Exception(
                $"OpenAI API error: {(int)httpResponse.StatusCode}\n{responseText}"
            );
        }

        return JsonNode.Parse(responseText)!.AsObject();
    }

    static JsonArray BuildTools()
    {
        return new JsonArray
        {
            new JsonObject
            {
                ["type"] = "function",
                ["name"] = "get_weather",
                ["description"] = "Get mocked weather information for a city.",
                ["parameters"] = new JsonObject
                {
                    ["type"] = "object",
                    ["properties"] = new JsonObject
                    {
                        ["city"] = new JsonObject
                        {
                            ["type"] = "string",
                            ["description"] = "City name, for example Tel Aviv or London."
                        }
                    },
                    ["required"] = new JsonArray { "city" },
                    ["additionalProperties"] = false
                },
                ["strict"] = true
            },

            new JsonObject
            {
                ["type"] = "function",
                ["name"] = "calculator",
                ["description"] = "Calculate a simple math expression.",
                ["parameters"] = new JsonObject
                {
                    ["type"] = "object",
                    ["properties"] = new JsonObject
                    {
                        ["expr"] = new JsonObject
                        {
                            ["type"] = "string",
                            ["description"] = "Math expression, for example 25 * 4 + 10."
                        }
                    },
                    ["required"] = new JsonArray { "expr" },
                    ["additionalProperties"] = false
                },
                ["strict"] = true
            },

            new JsonObject
            {
                ["type"] = "function",
                ["name"] = "get_current_time",
                ["description"] = "Get mocked current time for a timezone.",
                ["parameters"] = new JsonObject
                {
                    ["type"] = "object",
                    ["properties"] = new JsonObject
                    {
                        ["timezone"] = new JsonObject
                        {
                            ["type"] = "string",
                            ["description"] = "Timezone, for example Asia/Jerusalem."
                        }
                    },
                    ["required"] = new JsonArray { "timezone" },
                    ["additionalProperties"] = false
                },
                ["strict"] = true
            }
        };
    }

    static JsonObject BuildStructuredOutputSchema()
    {
        return new JsonObject
        {
            ["type"] = "json_schema",
            ["name"] = "final_tool_calling_response",
            ["strict"] = true,
            ["schema"] = new JsonObject
            {
                ["type"] = "object",
                ["additionalProperties"] = false,
                ["properties"] = new JsonObject
                {
                    ["answer"] = new JsonObject
                    {
                        ["type"] = "string"
                    },
                    ["tool_results"] = new JsonObject
                    {
                        ["type"] = "array",
                        ["items"] = new JsonObject
                        {
                            ["type"] = "object",
                            ["additionalProperties"] = false,
                            ["properties"] = new JsonObject
                            {
                                ["tool_name"] = new JsonObject
                                {
                                    ["type"] = "string",
                                    ["enum"] = new JsonArray
                                    {
                                        "get_weather",
                                        "calculator",
                                        "get_current_time"
                                    }
                                },
                                ["input_json"] = new JsonObject
                                {
                                    ["type"] = "string"
                                },
                                ["output_json"] = new JsonObject
                                {
                                    ["type"] = "string"
                                }
                            },
                            ["required"] = new JsonArray
                            {
                                "tool_name",
                                "input_json",
                                "output_json"
                            }
                        }
                    },
                    ["summary"] = new JsonObject
                    {
                        ["type"] = "string"
                    },
                    ["confidence"] = new JsonObject
                    {
                        ["type"] = "number"
                    }
                },
                ["required"] = new JsonArray
                {
                    "answer",
                    "tool_results",
                    "summary",
                    "confidence"
                }
            }
        };
    }

    static string CallTool(string toolName, JsonObject args)
    {
        return toolName switch
        {
            "get_weather" => GetWeather(args),
            "calculator" => Calculator(args),
            "get_current_time" => GetCurrentTime(args),
            _ => JsonSerializer.Serialize(new
            {
                error = $"Unknown tool: {toolName}"
            }, JsonOptions)
        };
    }

    static string GetWeather(JsonObject args)
    {
        string city = args["city"]?.GetValue<string>() ?? "Unknown";

        var result = new
        {
            city,
            temperature_c = 24,
            condition = "Sunny",
            humidity_percent = 40,
            source = "mock"
        };

        return JsonSerializer.Serialize(result, JsonOptions);
    }

    static string Calculator(JsonObject args)
    {
        string expr = args["expr"]?.GetValue<string>() ?? "";

        if (!Regex.IsMatch(expr, @"^[0-9+\-*/().\s]+$"))
        {
            return JsonSerializer.Serialize(new
            {
                expr,
                error = "Invalid expression",
                source = "mock"
            }, JsonOptions);
        }

        try
        {
            object value = new DataTable().Compute(expr, null);

            return JsonSerializer.Serialize(new
            {
                expr,
                result = Convert.ToDouble(value),
                source = "mock"
            }, JsonOptions);
        }
        catch
        {
            return JsonSerializer.Serialize(new
            {
                expr,
                error = "Could not calculate expression",
                source = "mock"
            }, JsonOptions);
        }
    }

    static string GetCurrentTime(JsonObject args)
    {
        string timezone = args["timezone"]?.GetValue<string>() ?? "Unknown";

        var result = new
        {
            timezone,
            current_time = "2026-06-04T12:00:00+03:00",
            source = "mock"
        };

        return JsonSerializer.Serialize(result, JsonOptions);
    }

    static string ExtractOutputText(JsonObject response)
    {
        string? outputText = response["output_text"]?.GetValue<string>();

        if (!string.IsNullOrWhiteSpace(outputText))
        {
            return outputText;
        }

        JsonArray output = response["output"]?.AsArray()
            ?? throw new Exception("Response does not contain output.");

        foreach (JsonNode? item in output)
        {
            JsonObject obj = item!.AsObject();

            if (obj["type"]?.GetValue<string>() != "message")
            {
                continue;
            }

            JsonArray? content = obj["content"]?.AsArray();

            if (content == null)
            {
                continue;
            }

            foreach (JsonNode? contentItem in content)
            {
                JsonObject contentObj = contentItem!.AsObject();

                if (contentObj["type"]?.GetValue<string>() == "output_text")
                {
                    return contentObj["text"]!.GetValue<string>();
                }
            }
        }

        throw new Exception("Could not extract final output text.");
    }
}