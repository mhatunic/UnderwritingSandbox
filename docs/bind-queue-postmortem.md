# Blameless postmortem za zaglavljeni Bind red

**Datum vježbe:** 24.12.2026. · **Okruženje:** izolovani Compose projekt
`us76-bind-incident` · **Klasifikacija vježbe:** simulirani SEV-2.

## Sažetak i uticaj

API je prihvatio demo Bind #1, a dispatcher je objavio poruku u RabbitMQ.
Poruka je čekala jer Bind worker nije mogao uspostaviti pretplatu na
`bind-requests`. Tokom zastoja API i njegove zavisnosti odgovarali su na
readiness provjeru. U stvarnom incidentu korisnik bi dobio `202 Accepted`, ali
bi izdavanje police čekalo obradu poruke. U ovoj vježbi uticaj je bio ograničen
na jedan demo zahtjev i odvojene testne podatke.

Od upisa zahtjeva do statusa `Bound` prošle su približno **2 minute i
2 sekunde**, uključujući vrijeme namijenjeno dijagnostici u vježbi. Nakon
vraćanja dozvole isti zahtjev izdao je jednu policu. Audit i portfolio
projekcija potvrđeni su za istu policu i isti događaj.

## Vremenska linija

Sva vremena su u UTC-u. Podaci su preuzeti iz snimaka API odgovora, read-only
SQL provjera, RabbitMQ brojača i OpenTelemetry logova vježbe.

| Vrijeme | Događaj |
|---|---|
| 13:43:22 | Zabilježen početak simulacije. U izolovanom brokeru ograničeno je čitanje reda `bind-requests` i zatvorena postojeća Bind AMQP veza. |
| 13:43:42.285 | PostgreSQL je upisao Bind #1. API je vratio `202 Accepted` i `Location: /bind-requests/1`. |
| 13:43:43.235 | Dispatcher je upisao `PublishedAt` za `bind-requested:1` nakon potvrđene objave u RabbitMQ. |
| 13:43:58 | Zabilježen zastoj. Status je bio `Requested`, a red je imao 1 Ready, 0 Unacked i 0 consumera. Readiness je bio `200`. |
| 13:45:43 | Zabilježen početak oporavka. Vraćena je početna dozvola i zatvorena Bind AMQP veza radi ponovnog spajanja. |
| 13:45:44.185 | Worker je započeo obradu iste poruke. |
| 13:45:44.269 | PostgreSQL je zabilježio `Bound` i izdavanje police #1. |
| 13:45:44.697 | Kafka outbox je zabilježio potvrđenu objavu događaja `PolicyBound`. |
| 13:45:44.795 | GET za isti Bind #1 potvrdio je status `Bound`. Naknadnom provjerom potvrđeni su prazan red, oba consumer commita i obje projekcije. |

## Uzrok i detekcija

Neposredni uzrok bila je namjerno uvedena promjena RabbitMQ dozvole. Korisnik
izolovanog brokera izgubio je pravo čitanja reda `bind-requests`, dok je i dalje
mogao objavljivati na exchange. Na ponovnom spajanju `BasicConsumeAsync` dobio
je `403 ACCESS_REFUSED`, pa je red ostao bez pretplaćenog consumera. Worker
je pokušavao ponovo uspostaviti pretplatu.

Readiness provjerava vezu i otvaranje RabbitMQ kanala. Ta provjera je uspijevala
i bez dozvole za pretplatu na konkretan red. Zastoj su otkrili stanje reda
`Ready > 0` uz `Consumers = 0` i greška pretplate u logu. Trace je dodatno suzio
problem: HTTP i publish span su postojali, a worker span pojavio se tek nakon
oporavka.

## Oporavak i provjera

Vratili smo početnu dozvolu na izolovanom brokeru i ponovo uspostavili AMQP vezu.
Worker je preuzeo već objavljenu poruku. Provjerili smo originalni Bind #1 preko
GET-a; za oporavak je bilo dovoljno vratiti obradu postojećeg zahtjeva.

- RabbitMQ je imao **0 Ready, 0 Unacked i 1 consumer** na glavnom redu.
- PostgreSQL je imao **1 inbox zapis i 1 policu** za Bind #1. Izvorni
  `PublishedAt` RabbitMQ outbox reda ostao je isti.
- Audit je upisao jedan `PolicyBound`, a MongoDB jedan dokument za policu #1.
  Oba Kafka consumera logovala su commit za EventId
  `6a4ad52d-7841-4bee-a8e0-6b8920448ba7` i isti TraceId
  `b62bc89c10254b669f8bd3ef4a43f05b` kao početni HTTP POST.

Koraci za dijagnostiku i oporavak dokumentovani su u
[runbooku za zaglavljeni Bind red](bind-queue-runbook.md).

## Akcije za prevenciju i raniju detekciju

Vlasnici su predloženi po ulozi. Pragovi su početni kriteriji za provjeru u
sandboxu.

| Akcija | Predloženi vlasnik | Kriterij završetka | Status |
|---|---|---|---|
| Pratiti `Ready` i broj Bind consumera u monitoringu brokera. | Operations | Upozorenje se aktivira kada `Ready > 0` i `Consumers = 0` traju 30 sekundi. Nakon oporavka se povuče. | Predloženo |
| Provjeriti stvarnu Bind pretplatu pri promjenama RabbitMQ dozvola. | Backend | Smoke test u izolovanom okruženju potvrđuje aktivnog consumera, šalje jedan demo Bind i provjerava `Bound` i jednu policu. Test prijavljuje grešku kad dozvola čitanja nedostaje. | Predloženo |
| Uključiti upozorenje za stare zahtjeve u `Requested` ili `Checking`. | Backend / Operations | Prag je ispod konfigurisanog Bind timeouta. Upozorenje sadrži `BindRequestId` i `TraceId` kad je dostupan, pa obuhvata i zastoj s porukama u `Unacked`. | Predloženo |
| Dokumentovati dijagnostiku i kriterije oporavka. | Backend | Runbook opisuje provjere reda, outboxa, tracea, police i oba Kafka consumera. | Završeno |
