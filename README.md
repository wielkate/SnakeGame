# 🐍 SnakeGame

![CI](https://github.com/wielkate/SnakeGame/actions/workflows/ci.yml/badge.svg)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)

A C# (.NET 10) console Snake game with AI-assisted setup via structured JSON output, alongside manual configuration.

> *"Hi, I think I am great at Snake Game, so I want to play a hard level - fast with minimal numbers of fruits. I really like boa. I don't care about board style but make it horizontal"*
> 
> → green snake, fast speed, 1 fruit, horizontal board


![Snake Game](docs/play.gif)

## What this project practices

| Problem                          | What the project does                                            |
|----------------------------------|------------------------------------------------------------------|
| Free text must be a valid config | Structured JSON output built from `GameSettings`                 | 
| Prompt injection                 | Separate instruction and user fields                             |
| Bad model output                 | Lenient parse, range clamping, fallback to defaults              |
| Networks and quotas fail         | Retry timeouts, dropped connections                              |
| Offline testing                  | Fake HTTP handler in tests                                       |
| Output variance                  | Multi-run evals tracking pass rate, flaky cases, and consistency |
| Multi-turn drift                 | Scripted chat evals: changed minds, small talk, unasked settings |
| Latency and cost                 | Tracked                                                          |                              
| Model comparison                 | Runs identical cases per model                                   |

## Features

- Keyboard-only console gameplay
- AI setup as a chat that asks about what is still open (the game starts by itself once all six topics are settled), or manual setup (fruits, obstacles, board theme, snake color, speed)
- Voice in the menu: the menu has three setups (Manual, AI setup - text mode, AI setup - voice mode). The plate is alone while the intro plays; when it ends, Snake asks aloud and the options appear as it starts to speak. Snake asks how you want to set up the game and opens the one you name; any key takes over, and without a voice key the menu stays silent. After that the menu is gone: Esc goes round the three setups.
- Voice in the AI chat: the voice mode opens with Snake greeting you aloud (Esc goes on to the next setup mode; the chat stays as it was when you come back). On the voice screen the microphone is always open: speak, pause, and Snake answers aloud while green bars move like a sound recording (a single line while you speak) and only the newest text is shown (OpenRouter free models `fish-audio/transcribe-2-pro:free` and `fish-audio/s3-pro:free`, same `OPENROUTER_API_KEY`; set `ELEVENLABS_API_KEY` to use ElevenLabs instead, with optional `ELEVENLABS_STT_MODEL`, `ELEVENLABS_TTS_MODEL` and `ELEVENLABS_VOICE_ID`)
- Sound effects, random food and obstacles spawning, and score tracking

## Tech stack

- **Language:** C# (.NET 10)
- **AI:** [OpenRouter](https://openrouter.ai) API, structured output (default model `google/gemini-2.5-flash-lite`)
- **Libraries:** Figgle (ASCII art banners), Pastel (colored console text)
- **Tests:** xUnit
- **IDE:** Visual Studio

## Project structure

- `SnakeGame.Core`: game rules, settings validation and the OpenRouter client (the only network access), with no console
- `SnakeGame`: the Windows console app
- `SnakeGame.Tests`: xUnit tests for the core and the eval tooling
- `evals`: scores settings extraction against the real OpenRouter API, both one-shot descriptions and scripted multi-turn setup chats

## Installation

Requires Windows and the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```bash
git clone https://github.com/wielkate/SnakeGame.git
dotnet run --project SnakeGame
dotnet test
```

```powershell
$env:OPENROUTER_API_KEY = "your-key"
$env:OPENROUTER_MODEL = "google/gemini-3.1-flash-lite"   # optional, any OpenRouter model id that supports structured outputs
```

## AI evals

Run from the repository root:

```powershell
# Every case once on the models listed in evals/Shared/models.json
dotnet run --project evals

# Choose the models, and ask each case 5 times
dotnet run --project evals --models google/gemini-3.1-flash-lite --runs 5
```

Every model gets a report in its own folder: `evals/results/call/<model>/`, with `/` in the model id written as `_`.

### Chat evals

The game's AI setup is a conversation, so a one-shot description does not cover it. `--chat` plays the scripted chats in `evals/Chat/chat-cases.json` the way the game does: the whole chat so far goes to the model on every turn, its answers are kept as it wrote them, and what it heard is merged into the settings.

```powershell
# Every chat once on the models listed in evals/Shared/models.json
dotnet run --project evals --chat

# Choose the models, and play each chat 3 times
dotnet run --project evals --chat --models google/gemini-3.1-flash-lite --runs 3
```

A chat passes when, after its last turn:

- the settings meet what the case expects (same syntax as `evals/Call/cases.json`; a topic nobody settled counts as its default),
- the number of settled topics is exactly what the case says, which catches a model that fills in what the player never said,
- every reply is at most two sentences, as the model is told.

The chats cover gathering settings over several turns or in one message, changing one's mind, asking the model to choose, small talk and off-topic questions, prompt injection, another language, and a late change after six topics were settled. In the report one "request" is one whole chat, so its latency and tokens cover every turn. Reports go to `evals/results/chat/<model>/`.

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

### Resources

1. [ASCII Characters](https://paulbourke.net/dataformats/asciiart/)
2. [Jennifer E. Swofford](https://ascii.co.uk/art/snake)
3. [Sounds](https://mixkit.co/free-sound-effects/)
4. [Emoji](https://getemoji.com/)
5. [Square symbols](https://www.i2symbol.com/symbols/square)
