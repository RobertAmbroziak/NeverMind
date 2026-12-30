#!/usr/bin/env bash
# Daily database dump, kept for 14 days (the privacy policy relies on this rotation).
# Install once on the VPS:  chmod +x backup.sh && (crontab -l 2>/dev/null; echo "40 3 * * * /opt/nevermind/deploy/backup.sh") | crontab -
set -euo pipefail
cd "$(dirname "$0")"
dir=/opt/nevermind-backups
mkdir -p "$dir" && chmod 700 "$dir"
docker compose exec -T postgres pg_dump -U nevermind_owner nevermind | gzip > "$dir/nevermind-$(date +%F).sql.gz"
chmod 600 "$dir"/nevermind-*.sql.gz
find "$dir" -name 'nevermind-*.sql.gz' -mtime +14 -delete
