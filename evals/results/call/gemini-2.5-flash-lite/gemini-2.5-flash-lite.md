# Eval run 2026-12-13 17:20 UTC

Each case was asked up to 5 time(s) per model. *Flaky* cases passed some runs and failed others. *Consistency* is the share of answers equal to the most common one. Errors count as failures. Tokens are prompt / output / thinking per request. Cost uses the prices in models.json, thinking counts as output, failed requests are left out.

## Models

| Metric                     | gemini-2.5-flash-lite |
| -------------------------- | --------------------: |
| Cases                      |                     4 |
| Requests                   |             20 of 255 |
| Pass rate                  |                  100% |
| Always pass                |                     4 |
| Flaky                      |                     0 |
| Errors                     |                     0 |
| Consistency                |                  100% |
| Latency p50 / p95          |       476 ms / 719 ms |
| Tokens in / out / thinking |           74 / 66 / 0 |
| Cost of the run            |               $0.0007 |
| Cost per request           |              $0.00003 |

## Pass rate by category

| Category | gemini-2.5-flash-lite |
| -------- | --------------------: |
| choices  |                  100% |

## gemini-2.5-flash-lite

| Case                  | Passed | Consistency | Latency p50 | What went wrong |
| --------------------- | -----: | ----------: | ----------: | --------------- |
| 01-fast-green         |    5/5 |        100% |      502 ms |                 |
| 02-slow-violet-bright |    5/5 |        100% |      513 ms |                 |
| 03-white-dim-medium   |    5/5 |        100% |      467 ms |                 |
| 04-normal-board       |    5/5 |        100% |      464 ms |                 |

