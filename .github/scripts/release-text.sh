#!/usr/bin/env bash
# Writes the release page text: this version's notes, then how to check the download.
# Usage: release-text.sh <version> <SHA-256> <repository>
set -euo pipefail
notes=$(awk -v version="## $1" '$0 == version { found = 1; next } /^## / { found = 0 } found' release-notes.md | tr -d '\r')
[ -n "$notes" ] || { echo "release-notes.md has no section for $1." >&2; exit 1; }
cat <<TEXT
$notes

## Check your download
SHA-256 of \`ChromaRGBConnectSetup-$1.exe\`:

\`\`\`
$2
\`\`\`

To check it, open PowerShell in your Downloads folder and run this. The result must match, in capitals or not:

\`\`\`powershell
Get-FileHash .\\ChromaRGBConnectSetup-$1.exe
\`\`\`

- **Virus scan:** Microsoft Defender scanned this installer and every file in it before release. The result is in \`virus-scan.txt\` below.
- **Built from this code:** GitHub certifies which code and build the installer came from. With the [GitHub CLI](https://cli.github.com), run \`gh attestation verify ChromaRGBConnectSetup-$1.exe --repo $3\`.
TEXT
