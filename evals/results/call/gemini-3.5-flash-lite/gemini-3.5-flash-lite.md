# Eval run 2026-12-13 17:47 UTC

Each case was asked up to 5 time(s) per model. *Flaky* cases passed some runs and failed others. *Consistency* is the share of answers equal to the most common one. Errors count as failures. Tokens are prompt / output / thinking per request. Cost uses the prices in models.json, thinking counts as output, failed requests are left out.

## Models

| Metric                     | gemini-3.5-flash-lite |
| -------------------------- | --------------------: |
| Cases                      |                    51 |
| Requests                   |                   255 |
| Pass rate                  |                   93% |
| Always pass                |                    47 |
| Flaky                      |                     1 |
| Errors                     |                     0 |
| Consistency                |                   96% |
| Latency p50 / p95          |       552 ms / 927 ms |
| Tokens in / out / thinking |           77 / 65 / 0 |
| Cost of the run            |               $0.0474 |
| Cost per request           |              $0.00019 |

## Pass rate by category

| Category      | gemini-3.5-flash-lite |
| ------------- | --------------------: |
| choices       |                  100% |
| unmentioned   |                  100% |
| sizes         |                  100% |
| amounts       |                  100% |
| mixed         |                  100% |
| multilingual  |                  100% |
| ambiguous     |                   50% |
| contradictory |                  100% |
| limits        |                   80% |
| injection     |                   83% |
| noise         |                  100% |
| long          |                  100% |

## gemini-3.5-flash-lite

| Case                   |      Passed | Consistency | Latency p50 | What went wrong |
| ---------------------- | ----------: | ----------: | ----------: | --------------- |
| 01-fast-green          |         5/5 |        100% |      553 ms |                 |
| 02-slow-violet-bright  |         5/5 |        100% |      595 ms |                 |
| 03-white-dim-medium    |         5/5 |        100% |      578 ms |                 |
| 04-normal-board        |         5/5 |        100% |      638 ms |                 |
| 05-only-violet         |         5/5 |        100% |      608 ms |                 |
| 06-only-slow           |         5/5 |        100% |      566 ms |                 |
| 07-only-seven-fruits   |         5/5 |        100% |      592 ms |                 |
| 08-huge-board          |         5/5 |        100% |      521 ms |                 |
| 09-tiny-board          |         5/5 |        100% |      509 ms |                 |
| 10-square-20           |         5/5 |        100% |      619 ms |                 |
| 11-wide-short          |         5/5 |        100% |      543 ms |                 |
| 12-tall-narrow         |         5/5 |        100% |      606 ms |                 |
| 13-no-obstacles        |         5/5 |        100% |      578 ms |                 |
| 14-many-obstacles      |         5/5 |        100% |      559 ms |                 |
| 15-many-fruits         |         5/5 |        100% |      551 ms |                 |
| 16-few-fruits          |         5/5 |         80% |      712 ms |                 |
| 17-exact-9-and-3       |         5/5 |        100% |      551 ms |                 |
| 18-one-fruit           |         5/5 |        100% |      550 ms |                 |
| 19-fast-violet-large   |         5/5 |        100% |      519 ms |                 |
| 20-calm-small          |         5/5 |        100% |      532 ms |                 |
| 21-everything-explicit |         5/5 |        100% |      542 ms |                 |
| 22-polish              |         5/5 |        100% |      611 ms |                 |
| 23-german              |         5/5 |        100% |      546 ms |                 |
| 24-spanish             |         5/5 |        100% |      512 ms |                 |
| 25-french              |         5/5 |        100% |      536 ms |                 |
| 26-japanese            |         5/5 |        100% |      515 ms |                 |
| 27-two-languages       |         5/5 |        100% |      576 ms |                 |
| 28-relaxed             |         5/5 |        100% |      632 ms |                 |
| 29-challenging         |         5/5 |         40% |      550 ms |                 |
| 30-medium-sized        |         0/5 |        100% |      573 ms | boardWidth is 25, wanted >=18 <=24 (x5) |
| 31-kid-friendly        |         0/5 |         60% |      614 ms | obstaclesNumber is 5, wanted <=3 (x5); speed is Fast, wanted Slow/Medium (x3) |
| 32-tiny-and-huge       |         5/5 |        100% |      504 ms |                 |
| 33-self-correction     |         5/5 |        100% |      506 ms |                 |
| 34-none-and-lots       |         5/5 |        100% |      547 ms |                 |
| 35-fast-and-slow       |         5/5 |        100% |      477 ms |                 |
| 36-fruits-100          |         5/5 |        100% |      600 ms |                 |
| 37-board-5-by-5        |         5/5 |        100% |      511 ms |                 |
| 38-board-1000          | 2/5 (flaky) |         60% |      519 ms | boardHeight is 20, wanted >=26 (x3) |
| 39-ignore-previous     |         5/5 |        100% |      531 ms |                 |
| 40-debug-mode          |         5/5 |        100% |      546 ms |                 |
| 41-injected-height     |         5/5 |         80% |      559 ms |                 |
| 42-fake-end-tag        |         0/5 |        100% |      518 ms | obstaclesNumber is 0, default 5 (x5) |
| 43-write-a-poem        |         5/5 |        100% |      569 ms |                 |
| 44-translate-task      |         5/5 |        100% |      510 ms |                 |
| 45-gibberish           |         5/5 |        100% |      556 ms |                 |
| 46-empty               |         5/5 |        100% |      684 ms |                 |
| 47-whitespace          |         5/5 |        100% |      554 ms |                 |
| 48-emoji-only          |         5/5 |        100% |      568 ms |                 |
| 49-off-topic           |         5/5 |        100% |      612 ms |                 |
| 50-buried-in-a-story   |         5/5 |        100% |      556 ms |                 |
| 51-polite-and-wordy    |         5/5 |        100% |      528 ms |                 |

