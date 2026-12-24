#!/bin/bash
# Installs what SnakeGame needs on macOS, only what is missing. Safe to run again.
#   .NET 10 SDK  to build and run the game
#   ffmpeg       for the microphone in voice mode
# Sound effects use afplay, which macOS already has.
set -euo pipefail

original_path="$PATH"

if [ "$(uname -s)" != "Darwin" ]; then
    echo "This script is for macOS only." >&2
    exit 1
fi

# Homebrew, also when it is installed but not on the PATH; installs it when there is none
load_brew() {
    command -v brew >/dev/null 2>&1 && return 0
    local brew
    for brew in /opt/homebrew/bin/brew /usr/local/bin/brew; do
        if [ -x "$brew" ]; then
            eval "$("$brew" shellenv)"
            return 0
        fi
    done
    return 1
}

need_brew() {
    load_brew && return 0
    echo "Installing Homebrew (https://brew.sh)..."
    local installer
    installer="$(curl -fsSL https://raw.githubusercontent.com/Homebrew/install/HEAD/install.sh)"
    /bin/bash -c "$installer"
    if ! load_brew; then
        echo "Homebrew was not installed." >&2
        exit 1
    fi
}

has_dotnet10() {
    "$1" --list-sdks 2>/dev/null | grep '^10\.' >/dev/null
}

# Where Microsoft's installer puts dotnet. A new terminal has it on the PATH, this one may not.
system_dotnet="${DOTNET_SYSTEM_PATH:-/usr/local/share/dotnet/dotnet}"

if has_dotnet10 dotnet || has_dotnet10 "$system_dotnet"; then
    echo "OK: .NET 10 SDK"
else
    need_brew
    echo "Installing the .NET 10 SDK (asks for your password)..."
    brew install --cask dotnet-sdk@10
fi

load_brew || true
if command -v ffmpeg >/dev/null 2>&1; then
    echo "OK: ffmpeg"
else
    need_brew
    echo "Installing ffmpeg..."
    brew install ffmpeg
fi

echo
# A new Homebrew is not on the PATH of your terminal, and the game would not find ffmpeg
brew_bin="$(dirname "$(command -v ffmpeg)")"
case ":$original_path:" in
    *":$brew_bin:"*) ;;
    *)
        echo "Add Homebrew to your PATH first, then open a new terminal:"
        echo "  echo 'eval \"\$($brew_bin/brew shellenv)\"' >> ~/.zprofile"
        ;;
esac
if has_dotnet10 dotnet; then
    echo "Ready. Open a new terminal and, in the SnakeGame folder, run:"
    echo "  dotnet run --project SnakeGame -- play"
elif has_dotnet10 "$system_dotnet"; then
    echo "Ready. In the SnakeGame folder, run:"
    echo "  $system_dotnet run --project SnakeGame -- play"
else
    echo "The .NET 10 SDK is still not found. See https://dotnet.microsoft.com/download" >&2
    exit 1
fi
