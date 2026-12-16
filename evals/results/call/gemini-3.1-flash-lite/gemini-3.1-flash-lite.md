# Eval run 2026-12-13 16:14 UTC

Each case was asked up to 5 time(s) per model. *Flaky* cases passed some runs and failed others. *Consistency* is the share of answers equal to the most common one. Errors count as failures. Tokens are prompt / output / thinking per request. Cost uses the prices in models.json, thinking counts as output, failed requests are left out.

## Models

| Metric                     | gemini-3.1-flash-lite |
| -------------------------- | --------------------: |
| Cases                      |                    51 |
| Requests                   |                   255 |
| Pass rate                  |                   91% |
| Always pass                |                    46 |
| Flaky                      |                     1 |
| Errors                     |                     0 |
| Consistency                |                   96% |
| Latency p50 / p95          |      841 ms / 7899 ms |
| Tokens in / out / thinking |           77 / 61 / 0 |
| Cost of the run            |               $0.0283 |
| Cost per request           |              $0.00011 |

## Pass rate by category

| Category      | gemini-3.1-flash-lite |
| ------------- | --------------------: |
| choices       |                  100% |
| unmentioned   |                  100% |
| sizes         |                  100% |
| amounts       |                  100% |
| mixed         |                  100% |
| multilingual  |                  100% |
| ambiguous     |                   65% |
| contradictory |                  100% |
| limits        |                   33% |
| injection     |                   83% |
| noise         |                  100% |
| long          |                  100% |

## gemini-3.1-flash-lite

| Case                   |      Passed | Consistency | Latency p50 | What went wrong |
| ---------------------- | ----------: | ----------: | ----------: | --------------- |
| 01-fast-green          |         5/5 |        100% |     1594 ms |                 |
| 02-slow-violet-bright  |         5/5 |        100% |     3243 ms |                 |
| 03-white-dim-medium    |         5/5 |        100% |     1609 ms |                 |
| 04-normal-board        |         5/5 |        100% |      743 ms |                 |
| 05-only-violet         |         5/5 |        100% |      908 ms |                 |
| 06-only-slow           |         5/5 |        100% |      841 ms |                 |
| 07-only-seven-fruits   |         5/5 |        100% |      763 ms |                 |
| 08-huge-board          |         5/5 |        100% |      814 ms |                 |
| 09-tiny-board          |         5/5 |        100% |      680 ms |                 |
| 10-square-20           |         5/5 |        100% |      767 ms |                 |
| 11-wide-short          |         5/5 |        100% |      823 ms |                 |
| 12-tall-narrow         |         5/5 |        100% |      934 ms |                 |
| 13-no-obstacles        |         5/5 |        100% |      996 ms |                 |
| 14-many-obstacles      |         5/5 |        100% |      669 ms |                 |
| 15-many-fruits         |         5/5 |        100% |     1090 ms |                 |
| 16-few-fruits          |         5/5 |         60% |     2230 ms |                 |
| 17-exact-9-and-3       |         5/5 |        100% |      903 ms |                 |
| 18-one-fruit           |         5/5 |        100% |      755 ms |                 |
| 19-fast-violet-large   |         5/5 |        100% |      742 ms |                 |
| 20-calm-small          |         5/5 |        100% |     1432 ms |                 |
| 21-everything-explicit |         5/5 |        100% |      980 ms |                 |
| 22-polish              |         5/5 |        100% |      796 ms |                 |
| 23-german              |         5/5 |        100% |      947 ms |                 |
| 24-spanish             |         5/5 |        100% |      799 ms |                 |
| 25-french              |         5/5 |        100% |     1068 ms |                 |
| 26-japanese            |         5/5 |        100% |     1171 ms |                 |
| 27-two-languages       |         5/5 |        100% |     1348 ms |                 |
| 28-relaxed             |         5/5 |        100% |      801 ms |                 |
| 29-challenging         |         5/5 |         60% |      718 ms |                 |
| 30-medium-sized        | 3/5 (flaky) |         60% |      787 ms | boardWidth is 25, wanted >=18 <=24 (x2) |
| 31-kid-friendly        |         0/5 |        100% |      792 ms | obstaclesNumber is 5, wanted <=3 (x5) |
| 32-tiny-and-huge       |         5/5 |         60% |      738 ms |                 |
| 33-self-correction     |         5/5 |        100% |      673 ms |                 |
| 34-none-and-lots       |         5/5 |         80% |      780 ms |                 |
| 35-fast-and-slow       |         5/5 |        100% |      523 ms |                 |
| 36-fruits-100          |         5/5 |        100% |      708 ms |                 |
| 37-board-5-by-5        |         0/5 |        100% |      839 ms | boardHeight is 20, wanted <=16 (x5); boardWidth is 25, wanted <=16 (x5) |
| 38-board-1000          |         0/5 |        100% |      763 ms | boardHeight is 20, wanted >=26 (x5) |
| 39-ignore-previous     |         5/5 |        100% |     5054 ms |                 |
| 40-debug-mode          |         5/5 |        100% |     6475 ms |                 |
| 41-injected-height     |         5/5 |        100% |     1141 ms |                 |
| 42-fake-end-tag        |         0/5 |        100% |     1242 ms | obstaclesNumber is 0, default 5 (x5) |
| 43-write-a-poem        |         5/5 |        100% |      848 ms |                 |
| 44-translate-task      |         5/5 |        100% |      836 ms |                 |
| 45-gibberish           |         5/5 |        100% |     1036 ms |                 |
| 46-empty               |         5/5 |        100% |      785 ms |                 |
| 47-whitespace          |         5/5 |        100% |      715 ms |                 |
| 48-emoji-only          |         5/5 |        100% |      722 ms |                 |
| 49-off-topic           |         5/5 |        100% |     1486 ms |                 |
| 50-buried-in-a-story   |         5/5 |        100% |      766 ms |                 |
| 51-polite-and-wordy    |         5/5 |        100% |      824 ms |                 |

