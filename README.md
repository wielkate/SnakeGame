# 🐍 SnakeGame

![CI](https://github.com/wielkate/SnakeGame/actions/workflows/ci.yml/badge.svg)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)

A C# (.NET 10) command-line Snake game for Windows, macOS and Linux, with AI-assisted setup via structured JSON output, alongside plain command-line options.

```bash
snake-game set openrouter-api-key   # once, the key is asked for
snake-game play --ai-typing         # describe the game you want
```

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

- Keyboard-only gameplay in the terminal (arrow keys; Ctrl+C quits), on Windows, macOS and Linux
- Three ways to set up a game: by hand (`--manual`), an AI chat (`--ai-typing`) or talking to it (`--ai-voice`), or pick in the menu
- AI setup is a chat that asks about what is still open; the game starts by itself once all six topics are settled
- Voice: the microphone is always open, you speak, pause, and Snake answers aloud (OpenRouter free models `fish-audio/transcribe-2-pro:free` and `fish-audio/s3-pro:free` with the same OpenRouter key, or ElevenLabs when its key is set)
- Keys, models and your favorite game settings are saved once in a config file
- Sound effects, random food and obstacles spawning, and score tracking

## A local model plays

```bash
ollama pull qwen3.5:4b
snake-game play --ai-player              # in real time, at your speed setting
snake-game play --ai-player --ai-waits   # the game waits for every answer
```

The game is the same as without the flag, but a model on your computer steers the snake. Every move it gets its head and the food as coordinates, what each move runs into, and a map, and a JSON schema limits the answer to a direction. It decides by itself, so it can crash. The side panel shows how long the last answer took.

- By default the game keeps its speed. The snake goes straight until an answer arrives, and that answer may be several moves old, so a slow model crashes. The clock starts with the model's first move.
- With `--ai-waits` the game stands still for each answer. When there is none within 10 seconds, a safe move is made and counted in the side panel.

 Ctrl+C quits.

LM Studio works too: `snake-game set local-ai-url http://localhost:1234/v1`, then set `local-ai-model` to the model you loaded.

## Tech stack

- **Language:** C# (.NET 10); Figgle (the big title and score) and NAudio (voice on Windows only) are the packages in the game itself
- **AI:** [OpenRouter](https://openrouter.ai) API, structured output (default model `google/gemini-2.5-flash-lite`)
- **Voice:** the Windows audio drivers through [NAudio](https://github.com/naudio/NAudio) on Windows (nothing to install), [ffmpeg](https://ffmpeg.org) on macOS and Linux
- **Tests:** xunit

## Project structure

- `SnakeGame.Core`: game rules, settings validation and the OpenRouter and speech clients (the only network access), with no console
- `SnakeGame`: the `snake-game` command-line program: commands, config file, the menu and setup screens, and the terminal game
- `SnakeGame.Tests`: xunit tests for the core, the command line and the eval tooling
- `evals`: scores settings extraction against the real OpenRouter API, both one-shot descriptions and scripted multi-turn setup chats

## Installation

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download).

On macOS, `./scripts/setup-mac.sh` (run after cloning) installs the SDK and ffmpeg if they are missing, with [Homebrew](https://brew.sh), which it also installs if needed.

```bash
git clone https://github.com/wielkate/SnakeGame.git
cd SnakeGame
dotnet pack SnakeGame --configuration Release --output nupkg
dotnet tool install --global --add-source ./nupkg SnakeGame
snake-game help
```

Without installing: `dotnet run --project SnakeGame -- play`. Tests: `dotnet test`.

Needs a terminal of about 80 x 23 characters or more (more for bigger boards) with colors and emoji.
Sound effects use the system's player: built in on Windows, `afplay` on macOS, `paplay`, `aplay` or `ffplay` on Linux. Without one the game is silent.

## Commands

| Command                | What it does                                                         |
|------------------------|----------------------------------------------------------------------|
| `snake-game play`              | Opens the menu (rain): choose manual, AI by typing or AI by voice |
| `snake-game play --manual`     | Sets the game up by hand, with a board preview                    |
| `snake-game play --ai-typing`  | Sets it up by chatting with the AI                                |
| `snake-game play --ai-voice`   | Sets it up by talking (macOS and Linux need ffmpeg too)           |
| `snake-game set <name> [value]`| Saves a setting in the config file                                |
| `snake-game config [path]`     | Shows every setting, where its value comes from, and the file     |
| `snake-game help [command]`    | Help                                                              |

After the setup a loading screen comes, then the game. Game options without a mode (`snake-game play --obstacles 0`) skip all of that and start the game at once, with your defaults for everything you did not give. In the setups Esc goes on to the next one, also when a mode flag picked the first; Ctrl+C quits.

```bash
snake-game set openrouter-api-key       # asked for, so it stays out of your shell history
snake-game set openrouter-model google/gemini-3.1-flash-lite
snake-game set speed medium             # a default for every game
snake-game play --speed slow --fruits 1 # for this game only
```

### Config file

The first run creates `config.toml` with the defaults, in four parts. Edit it by hand or with `snake-game set`:

```toml
# global game settings
speed = "fast"
snake-color = "green"
board = "dim"
height = 20
width = 25
fruits = 5
obstacles = 5

# API Keys
openrouter-api-key = ""
elevenlabs-api-key = ""

# models
openrouter-model = "google/gemini-2.5-flash-lite"
openrouter-stt-model = "fish-audio/transcribe-2-pro:free"
openrouter-tts-model = "fish-audio/s3-pro:free"
elevenlabs-stt-model = "scribe_v2"
elevenlabs-tts-model = "eleven_flash_v2_5"

# other
elevenlabs-voice = "JBFqnCBsd6RMkjVDRZzb"
microphone = ""
```

Game options for `play` are `--speed`, `--snake-color`, `--board`, `--height`, `--width`, `--fruits`, `--obstacles`. An empty value means not set.

The file is `%APPDATA%\snakegame\config.toml` on Windows and `~/.config/snakegame/config.toml` elsewhere (`snake-game config path` prints it; `SNAKE_CONFIG` moves it). It holds your keys, so on macOS and Linux only you can read it. Environment variables beat the file: `OPENROUTER_API_KEY`, `OPENROUTER_MODEL`, `OPENROUTER_STT_MODEL`, `OPENROUTER_TTS_MODEL`, `ELEVENLABS_API_KEY`, `ELEVENLABS_STT_MODEL`, `ELEVENLABS_TTS_MODEL`, `ELEVENLABS_VOICE_ID`. Every model has a default, so the file always shows what is used; OpenRouter's two speech models are used unless the ElevenLabs key is set.

On Windows voice mode uses the system's own audio, so nothing needs installing. On macOS and Linux the microphone is read through ffmpeg. If it picks the wrong one: `snake-game set microphone <name>` (part of the device name or its number on Windows, a PulseAudio source on Linux, a device index on macOS). If the microphone fails, the chat goes on by typing.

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
