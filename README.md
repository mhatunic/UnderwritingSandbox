# Underwriting Controls Sandbox

Razvojni projekat za učenje underwriting procesa i software engineeringa. Trenutno omogućava kreiranje i pregled submissiona, uz prikaz dostupnosti API-ja.

## Šta je potrebno

- Git za kloniranje repozitorija.
- Docker Desktop s pokrenutim Docker engineom i Docker Composeom.
- Slobodni lokalni portovi `4200`, `5181`, `5432` i `27017`.
- Internet veza pri prvom preuzimanju Docker imageova i dependencyja.

Provjeri da Docker radi:

```bash
docker version
docker compose version
```

## Pokretanje kroz Docker

Kloniraj repozitorij i u terminalu pređi u njegov root folder, gdje se nalazi `compose.yaml`:

```bash
git clone <repository-url>
cd underwritingApp
```

Ako si pri kloniranju koristio drugo ime foldera, koristi to ime u `cd` komandi.

Prije prvog pokretanja kopiraj primjer lokalne konfiguracije:

```bash
cp .env.example .env
```

U `.env` postavi svoj lokalni `POSTGRES_PASSWORD`. `.env` je isključen iz Gita;
`.env.example` je dio repozitorija. Ako `.env` već postoji, zadrži ga.

Pokreni aplikaciju:

```bash
docker compose up --build
```

Compose izgradi imageove aplikacije i pokrene API, frontend, PostgreSQL, MongoDB i RabbitMQ. Pri prvom pokretanju preuzimanje može potrajati. Logovi ostaju prikazani u terminalu; za zaustavljanje pritisni `Ctrl+C`.

Otvori:

- Frontend: http://localhost:4200
- API health: http://localhost:5181/health
- API submission lista: http://localhost:5181/submissions

Na početnoj stranici API status treba prikazati `Healthy`. `health` trenutno provjerava dostupnost API-ja, a ne bazu ili messaging servise.

Za pokretanje u pozadini umjesto toga koristi:

```bash
docker compose up --build -d
docker compose ps
docker compose logs -f
```

Iz prikaza logova izlazi se s `Ctrl+C`; to ne zaustavlja containere pokrenute u pozadini. Za zaustavljanje koristi:

```bash
docker compose stop
```

Za ponovno pokretanje postojećih zaustavljenih containera:

```bash
docker compose start
```

Izmjene source koda nisu automatski dostupne u izgrađenim imageovima. Nakon izmjene pokreni `docker compose up --build` da se izgradi nova verzija i ponovo pokrenu servisi.

Za automatski rebuild pri snimanju fajlova pokreni Compose Watch iz root foldera:

```bash
docker compose -f compose.yaml -f compose.watch.yaml up --build --watch
```

Dok komanda radi, izmjene u `backend` rebuildaju API, a izmjene u `frontend` rebuildaju Angular i Nginx container. Nakon frontend rebuilda osvježi browser. EF Core migracije primjenjuju se posebno pomoću `dotnet ef database update`.

## Kako su servisi povezani

`compose.yaml` definiše pet servisa:

| Service | Uloga | Lokalna adresa |
| --- | --- | --- |
| `api` | ASP.NET Core API; sluša na portu 8080 unutar containera | `localhost:5181` |
| `frontend` | Nginx poslužuje izgrađenu Angular aplikaciju na portu 80 unutar containera | `localhost:4200` |
| `postgres` | PostgreSQL 18; baza `underwriting`, korisnik `underwriting` | `localhost:5432` |
| `mongodb` | MongoDB 8.0 za quote read model | `127.0.0.1:27017` |
| `rabbitmq` | RabbitMQ broker za pozadinsku obradu Binda | `127.0.0.1:5672` za AMQP, `127.0.0.1:15672` za Management UI |

Browser šalje `/health` i `/submissions` na frontend adresu. Nginx ih prosljeđuje na `api:8080` preko Compose mreže. `depends_on` pokreće API container prije frontenda, ali ne garantuje da je API spreman za requestove.

PostgreSQL je pokrenut kao zaseban servis. API čeka njegov uspješan healthcheck,
i koristi EF Core za snimanje i čitanje submissiona u PostgreSQL-u.
Prije prvog korištenja primijeni migracije na bazu. Podaci ostaju u named volumeu nakon restarta.

## RabbitMQ u Dockeru

```bash
docker compose up -d --wait rabbitmq
docker compose ps rabbitmq
```

Otvori Management UI na http://127.0.0.1:15672. Compose za lokalni razvoj koristi korisnika
`underwriting` i lozinku `underwriting-dev` ako ih ne postaviš kroz `RABBITMQ_USER` i
`RABBITMQ_PASSWORD` u `.env`. Oba porta su dostupna samo preko lokalne adrese računara.
Unutar Compose mreže klijent koristi `rabbitmq:5672`.

RabbitMQ inicijalizira korisnika i lozinku pri prvom stvaranju podataka. Promjena `.env` sama
po sebi ne mijenja korisnika ili lozinku u postojećem `rabbitmq_data` volumeu.

Backend za Bind koristi direct exchange `underwriting.bind`. Ključ `bind.requested` vodi u
`bind-requests`, a `bind.dead` u završni red `bind-requests.dlq`. Ključevi `bind.retry.1`,
`bind.retry.2` i `bind.retry.3` vode u odgovarajuće retry redove. RabbitMQ iz njih proslijedi
poruku nazad pod ključem `bind.requested` nakon 2, 5 ili 15 sekundi. Topologiju deklarira
`BindRabbitMqTopology` pomoću .NET klijenta.

Za lokalno ponovno slanje jedne valjane poruke iz DLQ-a, nakon što otkloniš uzrok greške:

```bash
RABBITMQ_ENABLE_DLQ_REPLAY=true docker compose up -d --build api
curl -i -X POST http://127.0.0.1:5181/dev/bind-requests/dlq/replay
```

`202` vraća ID postojećeg Bind zahtjeva i `Location` za provjeru ishoda. `204` znači da
je DLQ prazan. `409` znači da postoje samo poruke kojima treba ispraviti sadržaj ili
`MessageId`. Te poruke ostaju u DLQ-u za pregled. `503` znači da ponovno slanje nije
potvrđeno. Endpoint je isključen dok opcija nije uključena.

## PostgreSQL u Dockeru

Za samostalno pokretanje baze i čekanje spremnosti:

```bash
docker compose up -d --wait postgres
docker compose ps postgres
docker compose exec postgres psql -U underwriting -d underwriting -c "SELECT current_database(), current_user;"
```

Named volume `postgres18_data` čuva podatke na `/var/lib/postgresql` unutar PostgreSQL 18 containera.
`docker compose stop` i `docker compose down` zadržavaju volume.
`docker compose down -v` briše volume i sve podatke baze.

PostgreSQL image pri inicijalizaciji praznog volumea kreira bazu i korisnika.
Naše aplikacijske tabele kasnije će kreirati EF Core migracije.
Promjena `POSTGRES_PASSWORD` u `.env` nakon inicijalizacije ne mijenja lozinku
postojećeg korisnika u bazi.

API container će pristupati bazi na `postgres:5432`, a lokalni alat na računaru
koristi `localhost:5432`. Browser komunicira s API-jem, ne direktno s bazom.

## MongoDB u Dockeru

Pokreni samo MongoDB i sačekaj da healthcheck potvrdi spremnost:

```bash
docker compose up -d --wait mongodb
docker compose exec mongodb mongosh --quiet --eval 'db.adminCommand({ ping: 1 })'
```

Očekivani odgovor je `{ ok: 1 }`. Compose koristi `mongosh` iz containera.
Na računaru se spajaš na `mongodb://127.0.0.1:27017`, a servisi na Compose
mreži koriste `mongodb://mongodb:27017`. Lokalni sandbox koristi MongoDB
bez autentifikacije, s host portom ograničenim na loopback adresu.
Volume `mongodb_data` čuva podatke na `/data/db` unutar containera.

Kad API radi, `curl -i http://127.0.0.1:5181/health/mongodb` provjerava vezu
iz samog API-ja. Očekivani odgovor je `200 Healthy`. API koristi bazu
`underwriting_read_model` i kolekciju `quotes` za projekciju. Healthcheck
izvršava `ping`, pa sam po sebi ne kreira kolekciju.

Pri pokretanju API-ja background worker osvježi dokumente za postojeće quoteove
iz PostgreSQL-a. Nakon uspješnog kreiranja quotea ili spremanja rate change
overridea, worker ponovo pročita taj quote i ažurira njegov dokument.
Za pregled jednog dijela projekcije koristi:

```bash
docker compose exec mongodb mongosh underwriting_read_model --quiet \
  --eval 'db.quotes.find({}, { _id: 1, submissionId: 1 }).limit(5).toArray()'
```

Lista **Quotes** na Submission details koristi
`GET /api/submissions/{submissionId}/quotes`, koji čita samo MongoDB.
Ako je upis potvrđen, a projekcija još nije stigla do liste, Angular prikaže
**Updating…** i ponovi čitanje. Dugme **Osvježi listu** pokreće novu provjeru.

## Osnovna provjera

1. Otvori frontend i provjeri da API status kaže `Healthy`.
2. Otvori `http://localhost:4200/new-submission`. Polja označena zvjezdicom su obavezna.
3. Prazna ili nevalidna forma ima disabled Save. Dodirni polje i napusti ga da vidiš inline grešku.
4. Nakon validnog snimanja aplikacija otvara `/submission-list?created=ID`, učitava listu iz API-ja i označava novi red.
5. Otvori `/submissions` na API adresi i pogledaj JSON listu.

Ako je port zauzet, zaustavi drugi lokalni API ili Angular server koji koristi isti port, pa ponovi pokretanje. Ako API još nije spreman ili stranica prikazuje grešku, provjeri `docker compose ps` i `docker compose logs`.

## Unit i architecture testovi

Uz instaliran .NET 10 SDK, iz root foldera repozitorija pokreni:

```bash
dotnet test backend/UnderwritingSandbox.sln
```

Prvi put je potreban pristup NuGetu za preuzimanje testnih paketa.
`UnderwritingSandbox.UnitTests` provjerava Domain broker approval pravilo bez baze:
approved → Passed, unapproved quote u Europe → Amber, unapproved bind → Failed,
unknown broker → Failed. Nedostajući approval ili neispravan kontekst također daju Failed.

`UnderwritingSandbox.ArchitectureTests` čita Domain `.csproj` i provjerava da
nema project references, EF Core paketa ni ASP.NET Core paketa/frameworka ili Web SDK-a.
Ovi testovi provjeravaju direktne deklaracije u tom fajlu; ne analiziraju
importovane build konfiguracije ili sve tranzitivne zavisnosti.

## Lokalni development bez Dockera

Za ovaj način potrebni su .NET 10 SDK i Node.js/npm kompatibilni s projektom. Ne pokreći lokalne procese i Docker servise na istim portovima istovremeno.

Za lokalni API postavi `ConnectionStrings__Underwriting` na konekciju prema
`localhost:5432`, uključujući lozinku iz `.env`. Compose tu varijablu postavlja
samo API containeru. Zatim iz root foldera pokreni API:

```bash
dotnet run --project backend/UnderwritingSandbox.Api --launch-profile http
```

U drugom terminalu pokreni Angular:

```bash
cd frontend
npm ci
npm start
```

Angular dev server koristi `src/proxy.conf.json` da proslijedi `/health` i `/submissions` lokalnom API-ju na portu `5181`. Docker varijanta koristi Nginx proxy.
