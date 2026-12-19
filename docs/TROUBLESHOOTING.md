# Troubleshooting

- **WebView2 Runtime Required:** Install the Evergreen Runtime from https://developer.microsoft.com/en-us/microsoft-edge/webview2/ and restart AI Browser.
- **Ollama shows Offline:** Ensure Ollama is running (`ollama serve`) and reachable at `http://localhost:11434`. Run `ollama list` to confirm at least one model is installed.
- **OpenAI / Azure OpenAI errors:** Check **Settings > Bipin AI** for valid HTTPS endpoint, deployment name (Azure), API version, and API key. Ensure your internet connection allows HTTPS access.
- **Resetting Logs:** Logs are stored in `%LocalAppData%\AIBrowserByBipin\logs`. You can clear old logs from **Settings > Privacy & Security > Clear Logs**.
- **Resetting Data:** Remove `%LocalAppData%\AIBrowserByBipin` while the app is closed to perform a clean reset.
