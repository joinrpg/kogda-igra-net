#!/usr/bin/env bash
# Проверяет собранный образ портала: стартует, видит базу, отвечает на пробы и отдаёт страницу.
# Поднимает свой Postgres в отдельной сети и всё за собой убирает.
#
#   utils/smoke-portal.sh [образ]
set -euo pipefail

image="${1:-joinrpg/kogda-igra-portal:latest}"
name="kogda-igra-smoke-$$"

cleanup() {
  docker rm -f -v "$name-app" "$name-db" > /dev/null 2>&1 || true
  docker network rm "$name" > /dev/null 2>&1 || true
}
trap cleanup EXIT

docker network create "$name" > /dev/null
docker run -d --name "$name-db" --network "$name" -e POSTGRES_PASSWORD=smoke postgres:15.18 > /dev/null
docker run -d --name "$name-app" --network "$name" -p 127.0.0.1::8080 \
  -e "ConnectionStrings__KogdaIgra=Host=$name-db;Database=postgres;Username=postgres;Password=smoke" \
  "$image" > /dev/null

fail() {
  echo "ОШИБКА: $1" >&2
  docker logs "$name-app" >&2 || true
  exit 1
}

address="$(docker port "$name-app" 8080/tcp | head -n 1)" || fail "контейнер не запустился"

# Проверяется тело, а не только код: без базы ready отвечает Degraded, но тоже с HTTP 200.
ready=""
for _ in $(seq 30); do
  ready="$(curl -fsS --max-time 5 "http://$address/health/ready" 2> /dev/null || true)"
  [ "$ready" = "Healthy" ] && break
  sleep 1
done
[ "$ready" = "Healthy" ] || fail "/health/ready: '$ready' вместо Healthy"

live="$(curl -fsS --max-time 5 "http://$address/health/live")" || fail "/health/live не отвечает"
[ "$live" = "Healthy" ] || fail "/health/live: '$live' вместо Healthy"

# Заголовок — как от прокси; без него страница ответит редиректом на https.
page="$(curl -fsS --max-time 10 -H 'X-Forwarded-Proto: https' "http://$address/")" || fail "главная не открывается"
[[ "$page" == *"<h1>"* ]] || fail "на главной нет заголовка"

echo "Образ $image работает"
