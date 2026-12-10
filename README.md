# 🐍 SnakeGame

![CI](https://github.com/wielkate/SnakeGame/actions/workflows/ci.yml/badge.svg)

This application was developed as part of an academic project for the User Interface (UI) subject. 


It's a modernized version of a classic **Snake game** implememted as a console application written in C# (.NET 10) featuring a keyboard-controlled menu and sound effects, and an optional AI‑powered configuration mode.

Players can set up the game manually or describe their desired settings in natural language — the app then interprets the description using the Gemini API (Flash‑Lite model) and generates the configuration automatically.

## How it works

Welcome screen → press Enter → choose AI or manual setup → configure → loading screen → play.

## Features

- **Keyboard‑controlled application**. No input required
- **AI‑assisted configuration**. Describe the game you want in plain language, and the AI generates the settings
- **Manual customization**. Choose number of fruits and obstacles, size and look of the board, snake color and speed
- **Sound effects**. Different sounds for intro, option selection, eating and game ending
- **Obstacles**. Choose from 0 to 10, placed randomly
- **Randomized food spawning**  
- **Score tracking**    

## Tech stack

- **Language:** C#
- **Framework:** .NET 10 (Windows)
- **AI Integration**: Gemini API (gemini-2.5-flash-lite)
- **Libraries:** Figgle (Generates ASCII art text banners), Pastel (Adds color to console text), Spectre.Console (Building rich console interfaces)
- **IDE:** Visual Studio

## Project structure

- `SnakeGame.Core`: game rules, settings validation and the Gemini client (the only network access), with no console
- `SnakeGame`: the Windows console app
- `SnakeGame.Tests`: xUnit tests for the core

## How the AI setup stays reliable

A language model is an unreliable dependency, so the game never trusts it:

- **Structured output.** Gemini is asked for JSON that matches a schema built from `GameSettings`, so the allowed ranges and choices have one source of truth.
- **Instructions and user text travel separately.** The description goes in the user message, not into the prompt.
- **Validation anyway.** Whatever comes back is parsed leniently and clamped into range; anything unreadable gives the default settings.
- **Retries.** Timeouts, dropped connections, `429` and `5xx` are retried up to three times with a growing delay. Errors a retry cannot fix (a bad key, a bad request) fail at once, and the player is told why.
- **Tested without the network.** `GeminiClientTests` replaces the HTTP layer with a fake handler.
- **Measured against the real model.** `evals/Eval.cs` sends 16 descriptions (choices, sizes, mixed requests, Polish, gibberish, a prompt-injection attempt) to Gemini and checks the settings that come back. It prints a Markdown table with the result of each case and the overall pass rate, and exits with code 1 below a threshold (80% by default). It needs a key and is not part of CI. Run it from the repository root; `--file` keeps `dotnet run` from starting the game instead:

  ```powershell
  dotnet run --file evals/Eval.cs
  ```

## UI Screens

<img width="1471" height="713" alt="image" src="https://github.com/user-attachments/assets/6c4ead3e-d13a-407c-b366-a1db4e34c42d" />
<img width="1429" height="150" alt="image" src="https://github.com/user-attachments/assets/024a26f3-be47-4d60-a204-76ac7189517d" />
<img width="1437" height="641" alt="image" src="https://github.com/user-attachments/assets/7cf7f855-d102-445b-900f-ba082fba1fd9" />
<img width="1455" height="700" alt="image" src="https://github.com/user-attachments/assets/6a14bc40-75ba-4820-aee3-6176713f69e1" />
<img width="1469" height="750" alt="image" src="https://github.com/user-attachments/assets/e134b7e5-3a33-4a70-a29b-866d637e399d" />
<img width="1419" height="563" alt="image" src="https://github.com/user-attachments/assets/fd82cde5-060f-4e8a-ad22-fddb9156eac7" />
<img width="1471" height="747" alt="image" src="https://github.com/user-attachments/assets/115a6e29-b977-44dd-8a29-d57eb67a0684" />
<img width="1451" height="526" alt="image" src="https://github.com/user-attachments/assets/2b2c8103-51e8-459f-956d-fa109188b25e" />

## Installation

Requires Windows and the [.NET 10 SDK](https://dotnet.microsoft.com/download).

Clone the repository:
   ```bash
   git clone https://github.com/wielkate/SnakeGame.git
  ```

Run the game:
```bash
dotnet run --project SnakeGame
```

Run the tests:
```bash
dotnet test
```

The AI setup needs a Gemini API key in the `GEMINI_API_KEY` environment variable (`GEMINI_MODEL` optionally overrides the model). Without it the game uses the default settings.

```powershell
$env:GEMINI_API_KEY = "your-key"
```

### Resources

1. [ASCII Characters](https://paulbourke.net/dataformats/asciiart/)
2. [Jennifer E. Swofford](https://ascii.co.uk/art/snake)
3. [Snake image](https://www.pngegg.com/en/png-ogczk)
4. [Sounds](https://mixkit.co/free-sound-effects/)
5. [Emoji](https://getemoji.com/)
6. [Square symbols](https://www.i2symbol.com/symbols/square)
