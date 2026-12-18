# US 6.4 — Obnova Portfolio Dashboarda iz Kafke

Portfolio consumer čita `PolicyBound` iz topica `underwriting-events`, radi upsert u
`underwriting_read_model.bound_policies` po `PolicyId` i potvrđuje offset poslije
MongoDB upisa. Offseti grupe `underwriting-portfolio` pripadaju samo toj grupi.
Postupak je provjeren na izolovanom Compose projektu.

## 1. Pripremi izolovani projekt i početno stanje

Koristi Compose projekt sa zasebnim volumenima i vlastitim portovima. Primjer
ispod koristi projekt `underwriting-us64-replay` i Dashboard na portu `14264`.
Zamijeni ime projekta ili portove ako već koristiš izolovanu instancu. Pokreni
komande iz korijena `underwritingApp`.

```bash
cat > /tmp/us64-replay.compose.yaml <<'YAML'
services:
  postgres:
    ports: !reset []
  mongodb:
    ports: !reset []
  kafka:
    ports: !reset []
  rabbitmq:
    ports: !reset []
  redis:
    ports: !reset []
  api:
    ports: !override ["127.0.0.1:15164:8080"]
  frontend:
    ports: !override ["127.0.0.1:14264:80"]
YAML

replay() {
  docker compose -p underwriting-us64-replay -f compose.yaml -f /tmp/us64-replay.compose.yaml "$@"
}

broker_tool() {
  replay exec -T kafka "/opt/kafka/bin/$1.sh" --bootstrap-server kafka:29092 "${@:2}"
}

replay ps
mkdir -p /tmp/us64-replay-results
results=/tmp/us64-replay-results
```

Prije resetovanja projekt treba imati podignute servise, migriran PostgreSQL i
nekoliko izdatih demo polica s objavljenim `PolicyBound` događajima. Za novu testnu
bazu primijeni migracije prije pokretanja API-ja i izdaj testne police kroz Bind.
Koristi fiksan skup polica tokom poređenja. Potvrdi da je portfolio projekcija
sustigla topic i da Dashboard zbir odgovara limitima bindanih opcija u
PostgreSQL-u. SQL poređenje kreće od `Policies`, ide preko `BindRequests` do
`QuoteOptions.Limit` i `Submissions.ClassOfBusiness`, a regiju pri Bindu čita iz
`PolicyBound` događaja spremljenog u PostgreSQL outboxu.

```bash
snapshot_policies() {
  replay exec -T mongodb mongosh --quiet underwriting_read_model --eval \
    "print(EJSON.stringify(db.getCollection('$1').find().sort({_id: 1}).toArray()))"
}

snapshot_policies bound_policies > "$results/policies-before.json"
replay exec -T redis redis-cli DEL underwriting:portfolio:limits:v1
curl -fsS http://127.0.0.1:14264/api/portfolio/limits > "$results/dashboard-before.json"

broker_tool kafka-get-offsets --topic underwriting-events --time -1 > "$results/topic-end-before.txt"
broker_tool kafka-consumer-groups --describe --group underwriting-portfolio > "$results/portfolio-before.txt"
broker_tool kafka-consumer-groups --describe --group underwriting-audit > "$results/audit-before.txt"
```

Provjeri da Kafka još ima potreban `PolicyBound` za svaku izdanu policu iz
početnog stanja. `--to-earliest` kreće od najranijeg **dostupnog** offseta po
particiji. Lokalni topic ima retention od 30 dana. Za istekle događaje potreban
je trajni izvor, poput arhive ili sačuvanog outboxa. Za potvrđene historijske
police kojima `PolicyBound` nikad nije zapisan koristi
[skriptu za backfill](../scripts/backfill-legacy-policy-bound.sql).

## 2. Zaustavi consumer, sačuvaj kolekciju i resetuj offsete

Portfolio i audit su background servisi u istom API procesu. Zaustavljanje
izolovanog API-ja privremeno pauzira oba. Prije reseta provjeri da portfolio
grupa ima `0` aktivnih članova. Preimenovanje kolekcije čuva dokumente i indekse.
Argument `false` odbija prepisivanje postojećeg backupa.

```bash
replay stop api
broker_tool kafka-consumer-groups --describe --group underwriting-portfolio --state

replay exec -T mongodb mongosh --quiet underwriting_read_model --eval '
const result = db.bound_policies.renameCollection("bound_policies_before_replay", false);
if (result.ok !== 1) throw new Error(JSON.stringify(result));
print(db.bound_policies_before_replay.countDocuments());
'

broker_tool kafka-consumer-groups --group underwriting-portfolio \
  --topic underwriting-events --reset-offsets --to-earliest --dry-run

# Nakon pregleda plana, primijeni reset iste grupe i istog topica.
broker_tool kafka-consumer-groups --group underwriting-portfolio \
  --topic underwriting-events --reset-offsets --to-earliest --execute
```

## 3. Pokreni API i provjeri rezultat

```bash
replay start api
curl -fsS --retry 8 --retry-all-errors --retry-delay 1 http://127.0.0.1:14264/health

broker_tool kafka-consumer-groups --describe --group underwriting-portfolio
cat "$results/topic-end-before.txt"
```

Ponavljaj pregled portfolio offseta dok potvrđeni offset svake particije ne
dostigne njen kraj snimljen prije replaya. Prazna particija može biti prikazana
bez potvrđenog offseta. Nakon što se kolekcija obnovi, osvježi portfolio Redis
ključ pa snimi nove rezultate.

```bash
snapshot_policies bound_policies > "$results/policies-after.json"
replay exec -T redis redis-cli DEL underwriting:portfolio:limits:v1
curl -fsS http://127.0.0.1:14264/api/portfolio/limits > "$results/dashboard-after.json"

diff -u "$results/policies-before.json" "$results/policies-after.json"
diff -u "$results/dashboard-before.json" "$results/dashboard-after.json"
broker_tool kafka-consumer-groups --describe --group underwriting-audit > "$results/audit-after.txt"
```

Provjeri ID-jeve i iznose svih polica, zbir svake grupe i ukupni zbir prema
početnom Dashboardu i SQL rezultatu. Usporedi audit `CURRENT-OFFSET` po
particiji jer se identitet consumera može promijeniti nakon restarta. Otvori
[izolovani Dashboard](http://127.0.0.1:14264/dashboard) i potvrdi prikaz.

Ako poređenje pokaže razliku, sačuvaj oba snapshota i rezervnu kolekciju.
Provjeri retention, Kafka lag, consumer logove i posljednji uspješan upis u
MongoDB prije ponovnog pokušaja.

## Automatizovana provjera

```bash
dotnet test backend/UnderwritingSandbox.IntegrationTests --configuration Release \
  --filter FullyQualifiedName~PortfolioReplayTests
```

Test ponovo pokreće stvarni portfolio consumer nad praznim read modelom i
resetuje stvarne Kafka offsete. Poredi dokumente, rezultate MongoDB agregacije
koju koristi Dashboard i audit offsete prije i poslije replaya.
