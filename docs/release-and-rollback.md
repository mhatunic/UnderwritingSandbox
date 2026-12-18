# Release i rollback

## Release nakon mergea

1. Nakon mergea provjeri da je CI na PR-u zelen. Dohvati `main` i provjeri koji commit sadrži US 6.6.

   ```bash
   git fetch origin main
   git log -1 --oneline origin/main
   ```

2. Ako je `origin/main` na commitu koji želiš objaviti, napravi anotirani tag i pushaj ga. Ako je `main` već otišao dalje, umjesto `origin/main` upotrijebi hash provjerenog release commita s `main`.

   ```bash
   git tag -a v0.6.0 origin/main -m "Sprint 6 release"
   git push origin v0.6.0
   ```

3. U GitHubu otvori **Releases → Draft a new release**. Odaberi postojeći tag `v0.6.0`, stavi naslov **v0.6.0 — Sprint 6** i kopiraj bilješke za `0.6.0` iz [changeloga](../CHANGELOG.md). Provjeri tag i objavi preko **Publish release**. Deployment je poseban korak.

## Brzi rollback Dashboarda

U Compose okruženju postavi `PORTFOLIO_DASHBOARD_ENABLED=false` u njegovom `.env`. Ako deployment prosljeđuje istu varijablu iz shell okruženja, promijeni vrijednost i tamo jer ona ima prioritet nad `.env`.

Iz direktorija postojeće instalacije, uz isti Compose projekt i konfiguracijske fajlove, ponovo kreiraj samo API container. Zatim restartuj frontend container kako bi Nginx ponovo razriješio adresu API-ja.

```bash
docker compose up -d --no-deps --no-build api
docker compose restart frontend
```

Provjeri preko iste adrese koju koristi browser. Primjer ispod koristi lokalni Compose port.

```bash
curl -fsS --retry 10 --retry-all-errors --retry-delay 1 http://127.0.0.1:4200/health
curl -fsS http://127.0.0.1:4200/api/features
curl -sS -o /dev/null -w '%{http_code}\n' http://127.0.0.1:4200/api/portfolio/limits
curl -fsS -o /dev/null http://127.0.0.1:4200/api/policies
```

Očekuj `"portfolioDashboardEnabled":false`, HTTP `404` za portfolio endpoint i uspješne odgovore za health i Policies. Osvježi browser da Angular ponovo pročita flag. Dashboard treba nestati iz sidebara, a direktni pristup ruti `/dashboard` treba preusmjeriti na listu submissiona. Kafka portfolio consumer nastavlja puniti MongoDB projekciju. Za ponovnu aktivaciju postavi `true`, ponovi pokretanje containera i provjeri da Dashboard ponovo učitava zbirove.

## Povratak cijele aplikacije

Ako problem zahvata i osnovni workflow, vrati uparene API i frontend imageove iz posljednje provjerene verzije. Prije narednog deploya sačuvaj identifikatore oba imagea i osiguraj da ostanu dostupni. Sačuvaj konfiguraciju te verzije i backup PostgreSQL-a. Za prvi tag kao prethodnu verziju koristi stvarni provjereni deploy identificiran Git commitom.

Primjer lokalne pripreme prije deploya označava imageove trenutno pokrenutih containera. Zamijeni `stable_2026_01` oznakom po kojoj možeš prepoznati konkretan deploy.

```bash
api_image_id=$(docker inspect --format '{{.Image}}' "$(docker compose ps -q api)")
frontend_image_id=$(docker inspect --format '{{.Image}}' "$(docker compose ps -q frontend)")
docker image tag "$api_image_id" underwriting-api:stable_2026_01
docker image tag "$frontend_image_id" underwriting-frontend:stable_2026_01
```

Prije povratka provjeri kompatibilnost prethodne verzije s trenutnom PostgreSQL schemom, Kafka i RabbitMQ porukama i konfiguracijom. Ako postoji nekompatibilna migracija ili poruka, prvo pripremi plan oporavka koji uzima u obzir podatke i poruke nastale nakon deploya.

Za povratak koristi istu Compose instalaciju i postojeće volume. Spremi sljedeće kao lokalni `compose.rollback.yaml` s oznakama prethodno sačuvanih imageova.

```yaml
services:
  api:
    image: underwriting-api:stable_2026_01
  frontend:
    image: underwriting-frontend:stable_2026_01
```

```bash
docker compose -f compose.yaml -f compose.rollback.yaml up -d --no-deps --no-build --pull never api frontend
```

Ako postojeći deploy koristi više Compose fajlova ili poseban naziv projekta, zadrži ih i stavi `compose.rollback.yaml` zadnji. Nakon povratka provjeri health, submission listu i prikaz postojeće police. Ako je potrebno rekonstruisati portfolio projekciju, slijedi [Kafka replay postupak](portfolio-kafka-replay.md).
