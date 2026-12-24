# Runbook za zaglavljeni Bind red

Koristi ovaj postupak kad API prihvati Bind, a zahtjev ostaje u `Requested` ili
`Checking`, ili kad broj poruka u `bind-requests` raste. Vježba za US 7.6 koristila
je odvojeni Compose projekt. U toj vježbi zastoj je klasificiran kao simulirani
SEV-2 jer je izdavanje polica stalo dok je API još odgovarao.

## 1. Potvrdi okruženje i identificiraj zahtjev

Pokreni komande iz korijena `underwritingApp`. Za lokalni Compose primjer koristi
postavke ispod. Za već pripremljenu izolovanu vježbu koristi funkciju i port iz
odjeljka **Izolovana vježba**. Uzmi ID zahtjeva iz odgovora na POST ili iz
zaglavlja `Location`. Potvrdi da su servis i port iz istog Compose projekta.

```bash
dc() { docker compose "$@"; }
api_url=http://127.0.0.1:5181
bind_id=1
bind_started_at='2026-12-24T13:43:22Z'  # Zamijeni početkom incidenta u UTC-u.
dc ps
date -u +%Y-%m-%dT%H:%M:%SZ
curl -sS -i "$api_url/health"
curl -sS -i "$api_url/health/ready"
curl -fsS "$api_url/bind-requests/$bind_id"
```

`202 Accepted` potvrđuje prihvat zahtjeva. `/health` pokazuje odgovara li API,
a `/health/ready` provjerava PostgreSQL, MongoDB, RabbitMQ i Kafku. Readiness
može vratiti `200` i kad RabbitMQ nema aktivnog Bind consumera. Zabilježi vrijeme,
`BindRequestId`, trenutni status, rezultat readinessa i uticaj na korisnike.
Ako je zahtjev već `Bound`, provjeri policu i projekcije. Ako je `Rejected`,
pročitaj `rejectionReasons` i provjeri je li razlog kontrola ili timeout.

## 2. Pronađi gdje je obrada stala

```bash
dc exec -T rabbitmq rabbitmqctl -q list_queues \
  name messages_ready messages_unacknowledged consumers

dc exec -T postgres psql -X -v ON_ERROR_STOP=1 -U underwriting \
  -d underwriting -v bind_id="$bind_id" <<'SQL'
SELECT b."Id", b."Status", b."RequestedAt", b."CompletedAt", b."RejectionReasons",
       o."MessageId", o."PublishedAt", o."TraceParent"
FROM "BindRequests" AS b
LEFT JOIN "OutboxMessages" AS o ON o."BindRequestId" = b."Id"
WHERE b."Id" = :'bind_id'::integer;
SQL

dc logs --no-color --since "$bind_started_at" api |
  rg 'BindOutboxDispatcher|RabbitMqBindRequestedPublisher|BindRequestWorker|ACCESS_REFUSED'
```

U outboxu `PublishedAt` označava potvrđenu objavu u RabbitMQ. U logu pronađi
`Accepted Bind request <ID>` i prepiši `TraceId`. Možeš ga uzeti i iz
`TraceParent` u outboxu, gdje je drugi dio između crtica ID cijelog tracea.

```bash
trace_id=b62bc89c10254b669f8bd3ef4a43f05b  # Zamijeni ID-jem tog zahtjeva.
dc logs --no-color --since "$bind_started_at" api | rg -C 6 -F "$trace_id"
```

Spanovi su vidljivi kad je uključen konzolni exporter. U vježbi su HTTP POST i
`bind.requested publish` imali isti `TraceId`. Worker je logovao
`ACCESS_REFUSED` pri pretplati, prije nego što je mogao napraviti span za
konkretnu poruku.

| Šta vidiš | Gdje provjeriti uzrok |
|---|---|
| `PublishedAt` je prazan | Provjeri dispatcher, vezu prema brokeru i greške pri potvrdi objave. Kad otkloniš uzrok, dispatcher sam ponovo pokušava objaviti isti outbox zapis. |
| `PublishedAt` postoji, `Ready > 0`, `Consumers = 0` | Poruka čeka u redu. Provjeri je li worker pokrenut i je li njegova pretplata uspjela. `ACCESS_REFUSED` upućuje na dozvolu za čitanje reda. |
| `Unacked > 0` se zadržava | Poruka je isporučena i broker čeka ACK. U traceu provjeri kontrole, upis ishoda i greške pri potvrdi poruke. |
| Poruka je u retry redu | Provjeri originalnu grešku i sljedeću isporuku. Retry redovi vraćaju poruke nakon 2, 5 ili 15 sekundi. |
| Poruka je u `bind-requests.dlq` | Provjeri uzrok i status zahtjeva prije ponovnog slanja. Postupak za lokalni DLQ je u [README-u](../README.md#rabbitmq-u-dockeru). Endpoint uzima sljedeću valjanu poruku, pa prvo potvrdi koju ćeš obraditi. |

## 3. Vrati obradu postojećeg zahtjeva

Otkloni uzrok utvrđen dijagnostikom. Ako je problem dozvola, vrati prethodno
odobrenu dozvolu za taj virtual host i red. Ponovo uspostavi AMQP vezu ako
postojeća veza zadržava staru dozvolu. Za izolovanu vježbu koristi komande iz
posljednjeg odjeljka.

Prati isti `BindRequestId` dok consumer ponovo preuzima poruke. Čuvaj postojeće
redove, outbox i inbox. Ponovni POST kreira novi Bind zahtjev, pa koristi GET za
provjeru oporavka. Ako je originalni zahtjev u međuvremenu istekao i postao
`Rejected`, potvrdi razlog i evidentiraj ishod. Novi zahtjev tada ide kroz
redovni Bind workflow.

```bash
curl -fsS "$api_url/bind-requests/$bind_id"
dc exec -T rabbitmq rabbitmqctl -q list_queues \
  name messages_ready messages_unacknowledged consumers
```

## 4. Potvrdi oporavak do police i Kafka consumera

Za uspješan Bind očekuj `Bound`, jednog aktivnog consumera u ovoj Compose
instanci i ispražnjen red u kontrolisanoj vježbi. U okruženju s novim zahtjevima
prati opadanje zastoja i napredak poruka. Provjeri jednu policu i jedan inbox
zapis za isti zahtjev, te objavu tačno jednog `PolicyBound` događaja.

```bash
dc exec -T postgres psql -X -v ON_ERROR_STOP=1 -U underwriting \
  -d underwriting -v bind_id="$bind_id" <<'SQL'
SELECT b."Id", b."Status", b."CompletedAt",
       (SELECT count(*) FROM "InboxMessages" i WHERE i."BindRequestId" = b."Id") AS inbox_rows,
       (SELECT count(*) FROM "Policies" p WHERE p."BindRequestId" = b."Id") AS policies
FROM "BindRequests" b
WHERE b."Id" = :'bind_id'::integer;

SELECT "Id" AS policy_id FROM "Policies" WHERE "BindRequestId" = :'bind_id'::integer;

SELECT o."EventId", o."PublishedAt", o."TraceParent", count(a."Id") AS audit_rows
FROM "UnderwritingOutboxMessages" o
LEFT JOIN "AuditEntries" a ON a."EventId" = o."EventId" AND a."EventType" = 'PolicyBound'
WHERE o."Payload"->>'eventType' = 'PolicyBound'
  AND o."Payload"->'payload'->>'bindRequestId' = :'bind_id'
GROUP BY o."Id";
SQL

dc logs --no-color --since "$bind_started_at" api |
  rg -F "$trace_id" | rg 'finished with status Bound|committed PolicyBound'

policy_id=1  # Postavi ID iz prethodnog SQL rezultata.
dc exec -T mongodb mongosh --quiet underwriting_read_model --eval \
  "print(EJSON.stringify(db.bound_policies.find({_id: Number('$policy_id')}).toArray()))"
```

Potvrdi da oba Kafka consumera loguju commit za isti `EventId` i isti
`TraceId`, da audit ima jedan red i da se u MongoDB nalazi dokument iste police.
Zapiši UTC vrijeme vraćanja dozvole, `CompletedAt` i potvrdu projekcije. Ako
Bind već jeste `Bound`, a nedostaje audit ili projekcija, nastavi dijagnostiku
Kafka outboxa ili odgovarajućeg consumera.

## Izolovana vježba

Komande za promjenu dozvola ispod namjerno izazivaju zastoj. Koristi ih samo na
zasebnom projektu `us76-bind-incident`, s vlastitim volumenima, migriranom bazom,
Kafkom s topicom `underwriting-events` i demo ponudom koja prolazi Bind kontrole.
U vježbi je API bio na portu `15181`; konzolni trace je bio uključen, a Bind
timeout produžen na 7.200 sekundi da isti zahtjev ostane dostupan do oporavka.

```bash
# Override s odvojenim portovima i timeoutom vježbe.
override=../outputs/us-7.6-bind-incident/compose.override.yaml
test -r "$override"
dc() { docker compose -p us76-bind-incident -f compose.yaml -f "$override" "$@"; }
api_url=http://127.0.0.1:15181

bind_connection_pid() {
  dc exec -T rabbitmq rabbitmqctl -q list_connections pid user client_properties |
    awk '/connection_name.*underwriting-bind/ && $2 == "underwriting" { print $1 }'
}

dc ps
dc exec -T rabbitmq rabbitmqctl -q list_permissions -p /
dc exec -T rabbitmq rabbitmqctl -q list_queues name messages_ready messages_unacknowledged consumers
```

Za novu vježbu override možeš napraviti lokalno. Ukloni host portove za
`postgres`, `mongodb`, `redis`, `rabbitmq` i `kafka` pomoću
`ports: !reset []`. Za `api` koristi `ports: !override ["127.0.0.1:15181:8080"]`,
uz `Observability__ConsoleTracingEnabled: "true"` i
`BindProcessing__TimeoutSeconds: "7200"`. Ako pokrećeš frontend, koristi
`ports: !override ["127.0.0.1:14200:80"]`.

Potvrdi da demo korisnik `underwriting` u vhostu `/` ima početne dozvole
`.* / .* / .*`. Snimi ih prije izmjene. Sljedeći blok zadržava dozvolu objave
na exchange i blokira samo čitanje iz `bind-requests`.

```bash
bind_pid=$(bind_connection_pid)
printf '%s\n' "$bind_pid" | awk 'NR==1 && /^<[^>]+>$/ { ok=1 } END { exit !(ok && NR==1) }' &&
  dc exec -T rabbitmq rabbitmqctl set_permissions -p / underwriting '.*' '.*' '^(?!bind-requests$).*' &&
  dc exec -T rabbitmq rabbitmqctl close_connection "$bind_pid" 'US 7.6 isolated fault'

dc exec -T rabbitmq rabbitmqctl -q list_queues name messages_ready messages_unacknowledged consumers
```

Kad red ima nula consumera i nula poruka, pošalji **jedan** Bind POST za
pripremljenu opciju. Zamijeni ID-jeve iz demo scenarija. Zabilježi ID iz odgovora
pa izvrši dijagnostiku iz odjeljka 2. U vježbi je `bind-requests` nakon POST-a
imao 1 Ready, 0 Unacked i 0 consumera.

```bash
curl -i -X POST "$api_url/submissions/1/quotes/1/options/1/bind"
```

Vrati snimljenu dozvolu. Ako postoji jedna Bind AMQP veza, zatvori je da se
worker ponovo spoji. Ako veze nema, worker će sam pokušati ponovno spajanje.

```bash
bind_pid=$(bind_connection_pid)
dc exec -T rabbitmq rabbitmqctl set_permissions -p / underwriting '.*' '.*' '.*' &&
  if [ -n "$bind_pid" ]; then
    printf '%s\n' "$bind_pid" | awk 'NR==1 && /^<[^>]+>$/ { ok=1 } END { exit !(ok && NR==1) }' &&
      dc exec -T rabbitmq rabbitmqctl close_connection "$bind_pid" 'US 7.6 restore consumer'
  fi
```

U provedenoj vježbi isti Bind #1 postao je `Bound`, red se ispraznio na
0 Ready i 0 Unacked uz jednog consumera, a jedna polisa i njen `PolicyBound`
potvrđeni su u obje projekcije.
