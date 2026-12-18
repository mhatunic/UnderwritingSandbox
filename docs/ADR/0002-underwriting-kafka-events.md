# ADR 0002 — Underwriting događaji u Kafki

## Kontekst

US-6.1 uvodi zajednički tok događaja za audit i portfolio dashboard.
Audit treba historiju odluka po submissionu, a dashboard treba ponovo
izgraditi podatke o izdanim policama iz istih događaja.

## Odluka

Koristimo topic `underwriting-events` s tri particije. Kafka key je
`SubmissionId` zapisan kao decimalni tekst. Događaji istog submissiona idu
u istu particiju i Kafka ih daje consumeru redom kojim su upisani u nju.
Redoslijed nastanka poslovnih događaja zavisi od redoslijeda njihovog
objavljivanja. Dispatcher mora čuvati redoslijed objave za isti submission.
Broj particija za postojeći topic držimo fiksnim tokom ovog sprinta.

Vrijednost poruke je JSON s poljima `eventId`, `eventType`, `version`,
`submissionId`, `occurredAt`, `actorId` i `payload`. `occurredAt` bilježi
vrijeme nastanka u UTC-u. `actorId` nosi identitet demo aktera ili sistemskog
workera. `eventId` ostaje isti pri ponavljanju objave i služi za deduplikaciju.
Ovo je verzija `1`. Nova opcionalna polja mogu se dodati kompatibilno, a
promjena koja lomi postojeći ugovor zahtijeva novu verziju.

| Događaj | Trenutak nastanka | Podaci u payloadu |
| --- | --- | --- |
| `SubmissionCreated` | Nakon spremanja novog submissiona | Broker i klasa osiguranja |
| `QuoteIssued` | Nakon spremanja nove ponude u sandboxu | Quote i njegova prva opcija |
| `ControlsEvaluated` | Kad poslovna akcija izvrši kontrole koje odlučuju o Quote ili Bind zahtjevu | Faza, dostupni identifikatori, ukupni status i ishod svake kontrole |
| `PolicyBound` | Kad je polisa trajno upisana | Polisa, Bind zahtjev, Quote, opcija, regija, klasa i ugovoreni limit |

`PolicyBound` nosi vrijednosti iz trenutka Binda kako bi dashboard mogao
izgraditi iste zbirove pri replayu. `ControlsEvaluated` je jedan izvještaj,
s pojedinačnim ishodima u `checks`. Na toj osnovi audit može prikazati svaki
ishod. Obični GET pregledi kontrola ne proizvode događaje poslovne odluke.

PostgreSQL outbox će držati događaje uz pripadajuće poslovne upise do objave.
RabbitMQ i dalje isporučuje `bind.requested` workeru. Audit i dashboard će
čitati Kafku kao dvije odvojene grupe, `underwriting-audit` i
`underwriting-portfolio`, svaka sa svojim offsetima.

## Lokalno okruženje

Compose pokreće jedan KRaft čvor s replication factorom `1`. Kontejneri
koriste `kafka:29092`, a klijenti na hostu `127.0.0.1:9092`. Named volume
`kafka_data` čuva log između ponovnih pokretanja kontejnera. Servis
`kafka-init` nakon healthchecka kreira topic s retentionom od 30 dana.
Replay može obuhvatiti historiju koju Kafka još čuva. Retention Kafka topica
je odvojen od pravila zadržavanja trajnih audit zapisa.

[Operativni postupak za replay Portfolio Dashboarda](../portfolio-kafka-replay.md)
