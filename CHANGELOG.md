# Changelog

## [0.6.0] — Sprint 6

### Dodano

- PostgreSQL outbox objavljuje verzionirane događaje `SubmissionCreated`, `QuoteIssued`, `ControlsEvaluated` i `PolicyBound` u Kafku. Događaji za isti submission koriste njegov ID kao ključ.
- Audit consumer sprema događaje u PostgreSQL. Submission Details prikazuje hronologiju i pojedinačne rezultate kontrola sačuvane uz događaje evaluacije.
- Dashboard prikazuje zbir ugovorenih limita po regiji i klasi osiguranja. Kafka consumer projektuje izdane police u MongoDB, a Redis čuva rezultate agregacije 60 sekundi.
- Dodani su postupak i integracijski test za Kafka replay kojim se potvrđuje da obnova Dashboarda daje iste police i zbirove. Skripta za backfill omogućava projekciju starijih polica.
- Vraćena je stranica **Policies** s linkovima na odgovarajuće submissione i Bind opcije.
- Kontrola `MaximumLineSize` provjerava udio osiguravača prema limitu podešenom po legal entity i klasi osiguranja. Primjenjuje se pri kreiranju quotea, dodavanju opcije i Bindu.
- Dashboard je iza feature flaga koji se može podesiti po okruženju. Flag upravlja prikazom u sidebaru, pristupom Angular ruti i dostupnošću API-ja.

## Upute za release

Vidi [release i rollback](docs/release-and-rollback.md).
