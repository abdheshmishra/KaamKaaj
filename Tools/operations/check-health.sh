#!/usr/bin/env bash
# Health and log check (NFR-OBS-001, step 11.5, D-128). Run every 5 minutes by Task Scheduler or cron on the server.
# Exit code 0 = all fine; 1 = something needs a person (the scheduler or an uptime service raises the alarm).
#
#   API_URL=https://api.example.org LOG_DIR=C:/WorkerMarketplace/logs BACKUP_DIR=D:/Backups \
#     bash Tools/operations/check-health.sh
#
# Checks (each one only when its setting is given):
#   API_URL     /health/live answers, /health/ready says Healthy (database reachable), both within SLOW_MS (default 2000)
#   LOG_DIR     the API's JSON log files (Serilog file sink, OPERATIONS.md): errors and fatal entries in the last
#               LOG_HOURS (default 24); any fatal entry (for example an unbalanced ledger journal) fails the check,
#               more than MAX_ERRORS (default 20) errors fails it too
#   BACKUP_DIR  the newest database backup is at most BACKUP_MAX_HOURS old (default 26: daily backups + slack, RPO 24 h)
set -uo pipefail

problems=0
say() { echo "$(date -u +%Y-%m-%dT%H:%M:%SZ) $1"; }
problem() { say "PROBLEM $1"; problems=$((problems + 1)); }
slow_ms="${SLOW_MS:-2000}"

if [ -n "${API_URL:-}" ]; then
  for path in /health/live /health/ready; do
    result=$(curl -s -m 10 -o /tmp/wm-health.$$ -w '%{http_code} %{time_total}' "${API_URL%/}$path") || result="000 0"
    code=${result%% *}
    ms=$(awk -v t="${result##* }" 'BEGIN { printf "%d", t * 1000 }')
    body=$(cat /tmp/wm-health.$$ 2>/dev/null); rm -f /tmp/wm-health.$$
    if [ "$code" != 200 ]; then
      problem "$path answered $code ${body:+($body)}"
    elif [ "$path" = /health/ready ] && ! grep -q '"status":"Healthy"' <<< "$body"; then
      problem "$path is not Healthy: $body"
    elif [ "$ms" -gt "$slow_ms" ]; then
      problem "$path took $ms ms (over $slow_ms)"
    else
      say "ok      $path $code in $ms ms"
    fi
  done
fi

if [ -n "${LOG_DIR:-}" ]; then
  hours="${LOG_HOURS:-24}"
  since=$(date -u -d "-$hours hours" +%Y-%m-%dT%H:%M:%S 2>/dev/null || date -u -v-"${hours}"H +%Y-%m-%dT%H:%M:%S)
  files=$(find "$LOG_DIR" -maxdepth 1 -name '*.json' -mmin -$((hours * 60 + 60)) 2>/dev/null)
  if [ -z "$files" ]; then
    problem "no log written in $LOG_DIR in the last $hours h (is the API running and logging?)"
  else
    # One JSON object per line; "@l" is missing for Information. Compare the time text, which sorts like time.
    recent=$(cat $files | awk -v since="$since" -F'"@t":"' 'NF > 1 { if (substr($2, 1, 19) >= since) print }')
    errors=$(grep -c '"@l":"Error"' <<< "$recent")
    fatal=$(grep '"@l":"Fatal"' <<< "$recent")
    max_errors="${MAX_ERRORS:-20}"
    if [ -n "$fatal" ]; then
      problem "$(grep -c . <<< "$fatal") fatal log entries in the last $hours h, the latest:"
      tail -3 <<< "$fatal" | sed -E 's/.*"@m":"([^"]{0,200}).*/        \1/'
    fi
    if [ "$errors" -gt "$max_errors" ]; then
      problem "$errors errors logged in the last $hours h (more than $max_errors)"
    else
      say "ok      log: $errors errors, $(grep -c . <<< "$fatal") fatal in the last $hours h"
    fi
  fi
fi

if [ -n "${BACKUP_DIR:-}" ]; then
  max_hours="${BACKUP_MAX_HOURS:-26}"
  newest=$(find "$BACKUP_DIR" -maxdepth 1 -name '*.bak' -printf '%T@ %f\n' 2>/dev/null | sort -rn | head -1)
  if [ -z "$newest" ]; then
    problem "no database backup in $BACKUP_DIR"
  else
    age_hours=$(( ( $(date +%s) - ${newest%%.*} ) / 3600 ))
    if [ "$age_hours" -gt "$max_hours" ]; then
      problem "newest backup ${newest#* } is $age_hours h old (more than $max_hours)"
    else
      say "ok      backup: ${newest#* } is $age_hours h old"
    fi
  fi
fi

if [ "$problems" -gt 0 ]; then say "$problems problem(s) found"; exit 1; fi
say "all checks passed"
