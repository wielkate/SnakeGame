### Eval results (2026-12-13)
51 cases × 5 times (255 requests per model). These runs predate the move to OpenRouter and went straight to the Gemini API, so latency and cost may differ through OpenRouter.

|                                | gemini-3.1-flash-lite | gemini-3.5-flash-lite |
|--------------------------------|----------------------:|----------------------:|
| Pass rate                      |                   91% |                   93% |
| Cases that always pass         |               46 / 51 |               47 / 51 |
| Flaky cases                    |                     1 |                     1 |
| Consistency                    |                   96% |                   96% |
| Latency p50 / p95              |      841 ms / 7899 ms |       552 ms / 927 ms |
| Slowest answer                 |                16.1 s |                 1.7 s |
| Tokens in / out / thinking     |           77 / 61 / 0 |           77 / 65 / 0 |
| Cost per request               |              $0.00011 |              $0.00019 |
| Cost of the run (255 requests) |               $0.0283 |               $0.0474 |

Gemini 3.5 is the better fit for an interactive game (latency), and 3.1 the cheaper one.