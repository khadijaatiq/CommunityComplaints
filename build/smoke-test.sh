#!/usr/bin/env bash
# Smoke test for a running CommunityComplaints deployment: is it up, can a resident register,
# log in and reach a page that needs a session? Used by the staging deploy in cd.yml.
#
#   build/smoke-test.sh https://localhost:8443
#
# -k accepts the self-signed staging certificate. Exits non-zero at the first failed check.
set -euo pipefail

BASE_URL="${1:-https://localhost:8443}"
EMAIL="smoke-$(date +%s)@example.com"
PASSWORD='Smoke-Test-1!'
JAR="$(mktemp)"
trap 'rm -f "$JAR"' EXIT

fail() { echo "SMOKE TEST FAILED: $*" >&2; exit 1; }

# Reads a page with the cookie jar and prints its anti-forgery token (needed to post any form).
token() {
  curl -sk -b "$JAR" -c "$JAR" "$BASE_URL$1" |
    grep -o 'name="__RequestVerificationToken" type="hidden" value="[^"]*"' |
    sed 's/.*value="//; s/"$//'
}

# Posts a form and prints "<status code> <redirect location>".
post() {
  local path="$1"; shift
  curl -sk -b "$JAR" -c "$JAR" -o /dev/null -w '%{http_code} %{redirect_url}' \
    --data-urlencode "__RequestVerificationToken=$(token "$path")" "$@" "$BASE_URL$path"
}

echo "1. Waiting for $BASE_URL to answer (up to 2 minutes)..."
for _ in $(seq 1 60); do
  [ "$(curl -sk -o /dev/null -w '%{http_code}' "$BASE_URL/Account/Login")" = "200" ] && break
  sleep 2
done
[ "$(curl -sk -o /dev/null -w '%{http_code}' "$BASE_URL/Account/Login")" = "200" ] || fail "login page did not return 200"
echo "   OK: login page returns 200"

echo "   Checking the health endpoint..."
health="$(curl -sk "$BASE_URL/health")"
[ "$health" = "Healthy" ] || fail "/health answered '$health', expected 'Healthy' (is the database reachable?)"
echo "   OK: /health reports Healthy (app and database are up)"

echo "2. Registering a new resident ($EMAIL)..."
result="$(post /Account/Register \
  --data-urlencode "Name=Smoke Test" --data-urlencode "Email=$EMAIL" \
  --data-urlencode "Role=Resident" --data-urlencode "Password=$PASSWORD" \
  --data-urlencode "ConfirmPassword=$PASSWORD")"
[[ "$result" == 302*"/Account/Login" ]] || fail "registration answered '$result', expected a redirect to /Account/Login"
echo "   OK: registered"

echo "3. Logging in..."
result="$(post /Account/Login --data-urlencode "Email=$EMAIL" --data-urlencode "Password=$PASSWORD")"
[[ "$result" == 302* && "$result" != *"/Account/Login"* ]] || fail "login answered '$result', expected a redirect away from the login page"
echo "   OK: logged in"

echo "4. Opening a page that needs a session..."
page="$(curl -sk -b "$JAR" -c "$JAR" -w '\n%{http_code}' "$BASE_URL/Complaints/Create")"
[ "$(tail -n1 <<< "$page")" = "200" ] || fail "/Complaints/Create did not return 200"
grep -q 'name="Title"' <<< "$page" || fail "/Complaints/Create did not show the complaint form"
echo "   OK: the new complaint form is shown"

echo "Smoke test passed."
