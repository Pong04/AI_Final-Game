@echo off
setlocal
cd /d "%~dp0"
set "WORD_SERVER_NODE="
for /f "delims=" %%N in ('where node.exe 2^>nul') do if not defined WORD_SERVER_NODE set "WORD_SERVER_NODE=%%N"
if not defined WORD_SERVER_NODE if exist "C:\Program Files\WindowsApps\OpenAI.CodexPrimaryRuntime.v26-1123-915-0_26.1123.915.0_x64__3k8sg7r9htsxt\dependencies\node\bin\node.exe" set "WORD_SERVER_NODE=C:\Program Files\WindowsApps\OpenAI.CodexPrimaryRuntime.v26-1123-915-0_26.1123.915.0_x64__3k8sg7r9htsxt\dependencies\node\bin\node.exe"
if not defined WORD_SERVER_NODE (
  echo Node.js was not found. Install Node.js 22 or newer and reopen this file.
  pause
  exit /b 1
)
if not exist ".env" (
  echo Missing .env file. Copy .env.example to .env and enter your API key.
  pause
  exit /b 1
)
echo Starting word server. Keep this window open while playing.
"%WORD_SERVER_NODE%" --env-file=".env" "server.mjs"
echo Word server stopped.
pause
