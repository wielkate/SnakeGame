make() {
  curl -fsS "https://api.elevenlabs.io/v1/text-to-speech/JBFqnCBsd6RMkjVDRZzb?output_format=mp3_44100_128" \
    -H "xi-api-key: $ELEVENLABS_API_KEY" -H "Content-Type: application/json" \
    -d "{\"text\": \"$2\", \"model_id\": \"eleven_flash_v2_5\"}" -o "SnakeGame/Sounds/$1"
}
make welcome.mp3 "Welcome to the Snake Game! How would you like to set it up: manually, with AI by typing, or with AI by voice?"
make menu-retry.mp3 "Sorry, I did not catch that. Manually, AI by typing, or AI by voice?"
make voice-mode-start.mp3 "Hey there! What's on your mind?"