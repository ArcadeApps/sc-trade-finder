#!/usr/bin/env bash
# Read the encrypted PFX from stdin. Never put its password on the command line.
set -euo pipefail
: "${WINDOWS_SIGNING_PASSWORD:?Missing Windows signing password}"
fingerprint=4217ac64bd41f5d6cb8f408616bb5f7f5b23ea3c134ae3772192425c504e65b0

umask 077
work=$(mktemp -d)
trap 'rm -rf -- "$work"' EXIT
cat > "$work/signing.pfx"
openssl pkcs12 -in "$work/signing.pfx" -passin env:WINDOWS_SIGNING_PASSWORD \
  -clcerts -nokeys -out "$work/signer.pem"
printf '%s' "$WINDOWS_SIGNING_PASSWORD" > "$work/password"
unset WINDOWS_SIGNING_PASSWORD

osslsigncode sign -pkcs12 "$work/signing.pfx" -readpass "$work/password" \
  -h sha256 -n 'SC Trade Finder' -in "$1" -out "$work/TradeFinder.exe"
osslsigncode verify -CAfile "$work/signer.pem" -require-leaf-hash "sha256:$fingerprint" \
  -in "$work/TradeFinder.exe"
install -m 644 "$work/TradeFinder.exe" "$2"
