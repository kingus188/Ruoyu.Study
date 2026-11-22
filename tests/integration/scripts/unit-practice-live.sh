#!/usr/bin/env bash
# Exercise the production student UI, BFF, Student and an actual Lexarbor image.
set -euo pipefail
: "${LEXARBOR_TEST_IMAGE:?Set LEXARBOR_TEST_IMAGE to a Lexarbor image containing unit practice}"
repo=$(cd "$(dirname "$0")/../../.." && pwd)
cd "$repo"
work=$(mktemp -d)
stack="unit-practice-$(basename "$work" | tr '[:upper:].' '[:lower:]-')"
runtime=${DOTNET_TEST_IMAGE:-mcr.microsoft.com/dotnet/sdk:10.0}
containers=()
network_created=false
cleanup() {
    for container in "${containers[@]}"; do docker rm -fv "$container" >/dev/null 2>&1 || true; done
    if "$network_created"; then docker network rm "$stack" >/dev/null; fi
    rm -rf -- "$work"
}
trap cleanup EXIT
run_host() {
    local alias=$1
    shift
    containers+=("$(docker run -d --name "$stack-$alias" --network "$stack" --network-alias "$alias" "$@")")
}
port() { docker port "$stack-$1" "$2/tcp" | cut -d: -f2; }
sql() { docker exec -i "$stack-db" psql -Xq -v ON_ERROR_STOP=1 -U postgres -d "$1"; }
wait_for() {
    local i
    for i in $(seq 1 60); do
        if "$@" >/dev/null 2>&1; then return 0; fi
        sleep 1
    done
    echo "Timed out waiting for the local practice fixture ($1)." >&2
    return 1
}

dotnet publish tests/integration/src/Ruoyu.Study.MockIdentity -c Release -o "$work/identity" --nologo >/dev/null
dotnet publish src/services/ruoyu.student/src/Host -c Release -o "$work/student" --nologo >/dev/null
dotnet publish src/user_portal/backend/WebApi -c Release -o "$work/portal" --nologo >/dev/null
npm --prefix src/user_portal/frontend run build > "$work/frontend-build.log" || { cat "$work/frontend-build.log"; exit 1; }
docker network create "$stack" >/dev/null
network_created=true
password=$(openssl rand -hex 24)
catalog_key=lxk_$(openssl rand -hex 32)
learning_key=lxk_$(openssl rand -hex 32)
notebook_key=lxk_$(openssl rand -hex 32)
run_host db -e "POSTGRES_PASSWORD=$password" -e POSTGRES_DB=lex postgres:16-alpine
wait_for docker exec "$stack-db" pg_isready -h 127.0.0.1 -U postgres
docker exec "$stack-db" createdb -U postgres student
run_host lex -p 127.0.0.1::5008 -e "ConnectionStrings__Default=Host=db;Database=lex;Username=postgres;Password=$password" \
    -e Lexarbor__BaseUrl=http://lex:5008 -e Lexarbor__AllowInsecureHttp=true -e "Lexarbor__ApiKey=$catalog_key" \
    -e "Lexarbor__Integration__ApiKey=$notebook_key" "$LEXARBOR_TEST_IMAGE"
lex="http://127.0.0.1:$(port lex 5008)"
wait_for curl -fsS "$lex/health/ready"
# Only fixture hashes are stored in PostgreSQL. Seed a second unit to check scope at both ends.
sql lex <<SQL
INSERT INTO business_api_key(id,secret_hash,caller_id,catalog,meaning_submissions,learning,created_at_unix_ms)
SELECT gen_random_uuid(),encode(sha256(convert_to(key,'UTF8')),'hex'),caller,catalog,submissions,learning,1
FROM (VALUES ('$learning_key','practice-browser',false,false,true),('$catalog_key','practice-catalog',true,false,false),
             ('$notebook_key','practice-notebook',false,true,false)) x(key,caller,catalog,submissions,learning);
INSERT INTO vocabulary_book(id,book_name,display_order,status,created_at,updated_at) VALUES
('managed-practice-fixture','Renamed AI supplement',0,true,now(),now()),('campus','校园英语',1,true,now(),now());
INSERT INTO enrichment_destination(id,book_id) VALUES ('expansion','managed-practice-fixture')
ON CONFLICT (id) DO UPDATE SET book_id = EXCLUDED.book_id;
INSERT INTO vocabulary_book_unit(id,book_id,number,title,created_at,updated_at)
VALUES ('greetings','campus',1,'问候',now(),now()),('school','campus',2,'学校',now(),now()),('empty','campus',3,'空单元',now(),now());
INSERT INTO vocabulary(id,word,created_at,updated_at) SELECT word,word,now(),now() FROM (VALUES ('library'),('classroom'),('hello')) t(word);
INSERT INTO vocabulary_meaning(id,vocabulary_id,book_id,meaning,created_at,updated_at)
SELECT word,word,'campus',meaning,now(),now() FROM (VALUES ('library','图书馆'),('classroom','教室'),('hello','你好')) t(word,meaning);
INSERT INTO vocabulary_meaning_unit(unit_id,meaning_id,book_id,section,entry_kind)
VALUES ('school','library','campus','','word'),('school','classroom','campus','','word'),('greetings','hello','campus','','word');
SQL
store=$(curl -fsS -H "X-Api-Key: $learning_key" "$lex/learning/v1/storage" | jq -er .storeId)
host_options=(-w /app -e CONSUL_HOST=127.0.0.1 -e CONSUL_PORT=1 -e CONSUL_RETRY_COUNT=0 -e CONSUL_ENABLE_CACHE=false -e Loki__Uri=http://127.0.0.1:1)
run_host identity -v "$work/identity:/app:ro" -w /app -e Identity__BaseUrl=http://identity:5002 -e Identity__Issuer=http://identity:5002 \
    "$runtime" dotnet Ruoyu.Study.MockIdentity.dll
run_host student "${host_options[@]}" -v "$work/student:/app:ro" -p 127.0.0.1::5005 \
    -e "ConnectionStrings__StudentDb=Host=db;Database=student;Username=postgres;Password=$password" \
    -e Lexarbor__BaseUrl=http://lex:5008 -e Lexarbor__AllowInsecureHttp=true -e "Lexarbor__ApiKey=$catalog_key" \
    -e "Lexarbor__Learning__ApiKey=$learning_key" -e "Lexarbor__Learning__StoreId=$store" "$runtime" dotnet Ruoyu.Study.Student.Host.dll
wait_for curl -fsS "http://127.0.0.1:$(port student 5005)/health"
sql student <<'SQL'
INSERT INTO student_profile(id,name,grade,created_at,updated_at)
VALUES ('51111111-1111-4111-8111-111111111111','单元联调学生',1,now(),now());
INSERT INTO student_user_mapping(student_id,user_id,is_default)
VALUES ('51111111-1111-4111-8111-111111111111','61111111-1111-4111-8111-111111111111',true);
SQL
run_host portal "${host_options[@]}" -v "$work/portal:/app:ro" -p 127.0.0.1::5003 -e ASPNETCORE_ENVIRONMENT=Testing \
    -e IdentityService__AppId=practice-student -e IdentityService__AppSecret=fixture-app-secret \
    -e IdentityService__Authority=http://identity:5002 -e IdentityService__Issuer=http://identity:5002 \
    -e StudentService__Url=http://student:5005 "$runtime" dotnet WebApi.dll
portal="http://127.0.0.1:$(port portal 5003)"
wait_for curl -fsS "$portal/health"
UNIT_PRACTICE_PORTAL="$portal" node tests/frontend/unit-practice.lexarbor.cjs
