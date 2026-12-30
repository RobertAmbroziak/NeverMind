#!/usr/bin/env bash
# Prepares what the server publishes for a signed APK:
#   NeverMind-<version>.apk  the package
#   android.json             the current version, read by the web application (download link, update notice)
#   assetlinks.json          proves that the app and the domain belong together (no browser bar in the app)
# Usage: ANDROID_VERSION_CODE=7 ANDROID_PACKAGE_ID=… ANDROID_KEYSTORE_FILE=… ANDROID_KEYSTORE_PASSWORD=… ./release-files.sh app-release.apk output-dir
set -euo pipefail
apk=$1
out=$2
here=$(cd "$(dirname "$0")" && pwd)
base=$(sed -n "s/^nevermind\.versionBase=//p" "$here/gradle.properties" | tr -d '\r')

version="$base.$ANDROID_VERSION_CODE"
file="NeverMind-$version.apk"
fingerprint=$(openssl pkcs12 -in "$ANDROID_KEYSTORE_FILE" -nokeys -passin env:ANDROID_KEYSTORE_PASSWORD \
    | openssl x509 -noout -fingerprint -sha256 | cut -d= -f2)
[[ "$fingerprint" =~ ^([0-9A-F]{2}:){31}[0-9A-F]{2}$ ]] || { echo "Cannot read the certificate of the signing key." >&2; exit 1; }

mkdir -p "$out"
cp "$apk" "$out/$file"
cat > "$out/android.json" <<JSON
{
  "versionCode": $ANDROID_VERSION_CODE,
  "versionName": "$version",
  "url": "/downloads/$file",
  "size": $(wc -c < "$apk" | tr -d ' '),
  "sha256": "$(sha256sum "$apk" | cut -d' ' -f1)"
}
JSON
cat > "$out/assetlinks.json" <<JSON
[
  {
    "relation": ["delegate_permission/common.handle_all_urls"],
    "target": {
      "namespace": "android_app",
      "package_name": "$ANDROID_PACKAGE_ID",
      "sha256_cert_fingerprints": ["$fingerprint"]
    }
  }
]
JSON
