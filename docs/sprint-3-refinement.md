# Refinement backloga za Sprint 3

**Datum:** 18. novembar 2026.  
**Tema:** Controls service za brokere, klijente, sanctions i licensing

Ovaj dokument bilježi radni refinement za US-3.1 do US-3.7. Acceptance criteria i procjene su prijedlozi za planiranje. Stavke označene za team leada treba potvrditi prije nego što se odgovarajući story smatra Ready.

## Sprint Goal

Pokrenuti underwriting provjere zajedno, prikazati pojedinačne i ukupne rezultate i osigurati da jedan neuspješan check ne sakrije rezultate ostalih.

## Procjene storyja

| Story | Veličina u backlogu | Predloženi story points | Status refinementa |
| --- | --- | ---: | --- |
| US-3.1 | L | 8 | Team lead treba potvrditi pravilo za submission bez risk locations |
| US-3.2 | M | 5 | Potvrditi razrješavanje Pending zapisa i NBI rezultat |
| US-3.3 | M | 8 | Potvrditi podatke dodatnih strana, matching i attestation |
| US-3.4 | M | 5 | Potvrditi izvor underwriter lokacije i legal entity |
| US-3.5 | M | 8 | Potvrditi polja lokacije i pravila koja se provjeravaju |
| US-3.6 | S | 3 | Zavisi od edit toka iz US-3.5 |
| US-3.7 | S | 2 | Predložena GitHub branching i PR strategija |
| **Ukupno** |  | **39** | Predložene procjene; nisu sprint commitment |

Tracker još nema upotrebljiv Sprint 2 velocity za poređenje. Prije nego što se 39 points koristi kao planirani kapacitet, treba upisati stvarni status Sprint 2 storyja i njihove points.

## Refinovani user storyji

### US-3.1 — Pokrenuti sve kontrole zajedno

Kao underwriter, želim da se sve primjenjive provjere za sačuvani submission pokrenu zajedno i prikažu pojedinačno i kroz jedan ukupni rezultat, kako bih odjednom vidio sve probleme.

Acceptance criteria:

- Kada se otvori detail stranica sačuvanog submissiona, pokreću se sve primjenjive Quote-stage provjere: broker, customer, sanctions, licensing i pravila za svaku risk location.
- Svaki rezultat prikazuje check, status i poruku. Rezultat za risk location prikazuje i lokaciju.
- Ukupni rezultat je `Failed` ako je barem jedan check `Failed`; u suprotnom je `Amber` ako je barem jedan `Amber`; inače je `Passed`.
- `Not applicable` se prikazuje odvojeno i ne ulazi u izračun ukupnog rezultata.
- Poslovni neuspjeh ili tehnička greška jednog checka ne zaustavlja ostale. Tehnička greška daje `Failed` za taj check uz razumljivu poruku za korisnika.
- Dodavanje checka ne zahtijeva izmjenu orchestration logike.
- **Privremeno pravilo:** bez risk locations lokacijska provjera vraća `Failed` i poruku da nedostaju podaci. Team lead treba potvrditi ovo pravilo.

Dogovoreni tok: nakon uspješnog čuvanja otvara se `/submissions/{id}`. Detail stranica traži rezultate provjera. Rezultati se ponovo računaju pri svakom otvaranju i ne čuvaju se kao historijski snapshot. Role authorization dolazi u US-8.1.

### US-3.2 — Povezati i označiti Insured zapise

Kao data steward, želim da se novi insured poveže s odgovarajućim customer master zapisom ili označi kao `Pending` za pregled, kako submissioni ne bi stvarali neprovjerene duplikate.

Acceptance criteria:

- Ako tačno jedan postojeći Insured master zapis odgovara unesenom imenu nakon uklanjanja viška razmaka i poređenja bez obzira na velika/mala slova, submission koristi njegov `InsuredId` i ne pravi duplikat.
- Ako je pronađeni zapis već `Pending`, status ostaje `Pending`. Samo podudaranje imena ga ne potvrđuje.
- Ako match ne postoji, kreira se jedan Insured zapis sa statusom provjere `Pending`, povezuje se sa submissionom i prikazuje na data steward listi. Status submissiona ostaje `Submitted`.
- Dok je Insured zapis `Pending`, customer check vraća `Failed` na binding `Quote` i na `Bind`.
- Na `NBI`, customer check dozvoljava NBI i vraća `Amber` s objašnjavajućom porukom. **Team lead treba potvrditi da je `Amber` ispravan status.**
- Ako se ime poklapa s više postojećih zapisa, sistem ne bira nijedan automatski, nego slučaj označava za data steward pregled.

U ovom sandboxu Customer predstavlja postojeći Insured master zapis; ne predlaže se posebna Customer tabela. Matching samo po imenu je pojednostavljenje za izmišljene podatke i nije pouzdan dokaz identiteta u stvarnom osiguranju. Data steward lista je read-only u ovom storyju. Team lead treba potvrditi kako se razrješavaju ili spajaju Pending zapisi i kako se postojeći Insured zapisi inicijalno popunjavaju statusom.

### US-3.3 — Provjeriti insured i dodatne strane

Kao compliance officer, želim da se insured i sve dodatne strane provjere prema izmišljenoj sanctions listi, kako nerazriješen hit ne bi mogao proći do binda.

Acceptance criteria:

- Kada se pokrene Quote ili Bind provjera, insured i sve dodatne strane evidentirane na submissionu provjeravaju se prema sintetičkoj listi iz konfiguracije.
- Nerazriješen hit vraća `Amber` na `Quote` i `Failed` na `Bind`. Rezultat navodi stranu i stavku liste koja se poklopila.
- Underwriter može označiti hit kao false positive samo uz obavezan razlog. Bilježe se odluka, razlog i vrijeme. Potvrđen hit ostaje blokirajući.
- `Bind` je dozvoljen samo kada nema nerazriješenih hitova i kada je zabilježen potreban sanctions attestation.
- Nedostajuća ili neispravna sanctions-list konfiguracija sprečava pokretanje aplikacije.

Trenutna forma i model ne pohranjuju dodatne strane. Prije implementacije team lead treba potvrditi koja se polja strana prikupljaju, matching pravilo, način evidentiranja attestationa i da li promjena strane poništava raniji review ili attestation. Role authorization dolazi u US-8.1.

### US-3.4 — Provjeriti licensing konfiguraciju

Kao compliance officer, želim da sistem provjeri da li underwriterova lokacija može pisati na odabranoj legal entity koristeći validiranu JSON konfiguraciju, kako bi se licensing pravila mogla mijenjati bez izmjene koda.

Acceptance criteria:

- Pri pokretanju aplikacije provjeravaju se obavezna JSON polja i jedinstvenost kombinacije underwriter lokacije i legal entity.
- Neispravna konfiguracija ili duplirana kombinacija sprečava pokretanje. Promjene konfiguracije važe nakon restarta.
- Dozvoljena kombinacija vraća `Passed`.
- Konfigurisana nedozvoljena ili nepoznata kombinacija vraća `Failed`.
- Konfigurisan `Not applicable` rezultat prikazuje se drugačije od `Not allowed` i ne tretira se kao `Passed`.

Team lead treba odrediti izvor underwriter lokacije i odabrane legal entity. Trenutno nijedno nije dio submission modela ili autentifikovanog korisničkog konteksta. Nepoznate kombinacije failaju zatvoreno. Role authorization dolazi u US-8.1.

### US-3.5 — Urediti risk locations i vidjeti rezultate

Kao underwriter, želim dodavati risk locations i vidjeti rezultat svakog pravila uz RAG boju za svaku lokaciju, kako bih znao šta treba ispraviti.

Acceptance criteria:

- Risk locations se mogu dodavati i uklanjati u reactive formi i čuvaju se uz submission.
- Sačuvane lokacije ostaju nakon ponovnog učitavanja stranice.
- Results panel za svaku lokaciju prikazuje svako primjenjivo pravilo, njegov rezultat i poruku.
- Prikazuju se i statusni tekst i RAG boja: `Passed`/Green, `Amber`/Amber i `Failed`/Red. `Not applicable` se prikazuje posebno.
- Ako nisu sačuvane risk locations, lokacijska provjera vraća `Failed`, a ne `Passed`. Team lead treba potvrditi ovo pravilo.

Backlog ne definiše polja lokacije ni pravila koja se provjeravaju za svaku lokaciju. Team lead ih treba definisati prije nego story bude Ready. Story zavisi od result contracta iz US-3.1 i sigurnog edit toka iz US-3.6. Role authorization dolazi u US-8.1.

### US-3.6 — Spriječiti snimanje zastarjele verzije submissiona

Kao underwriting assistant, želim dobiti obavijest ako je neko drugi promijenio submission dok sam ga uređivao, kako ne bih prebrisao njegov rad.

Acceptance criteria:

- API vraća version uz submission i pri snimanju traži onu verziju koju je editor posljednju učitao.
- Snimanje sa aktuelnom verzijom ažurira submission i povećava version.
- Ako dva editora učitaju istu verziju, prvo snimanje uspijeva, a kasnije zastarjelo snimanje vraća HTTP `409` i ne prepisuje prvo.
- UI objašnjava konflikt i omogućava assistantu da ponovo učita najnoviji submission prije nastavka.

Predložena implementacijska napomena: koristiti application-managed integer version uz EF Core optimistic concurrency. Povećati je pri izmjeni submissiona i risk locations. Zavisi od edit/save toka u US-3.5.

### US-3.7 — Zahtijevati pull request i review

Kao team lead, želim da svaka izmjena ide kroz pull request sa opisom i review checklistom, kako bi kvalitet bio provjeren prije mergea.

Acceptance criteria:

- ADR bilježi branching strategiju: kratkotrajni feature branch iz `main`, koji se kroz pull request spaja u `main`.
- GitHub pull request template traži story, sažetak, acceptance-criteria checklist, korake provjere i reviewer checklist.
- Svaka izmjena se predlaže kroz pull request. Prije mergea Claude radi rigorozan review prema checklisti. Neriješeni kritični nalazi blokiraju merge ili se izričito dokumentuju za ljudskog reviewera.
- Repo sadrži technical-debt fajl sa poznatim dugom i narednim korakom.

Origin repozitorija je GitHub. Predloženi fajlovi su `.github/PULL_REQUEST_TEMPLATE.md`, `docs/adr/0001-branching-strategy.md` i `docs/technical-debt.md`. CI nije dio ovog storyja; nalazi se u kasnijem backlogu.

## Odluke team leada prije Sprint planninga

1. Potvrditi da li submission bez risk locations treba vratiti `Failed`.
2. Definisati kako data steward razrješava Pending zapise i spaja duplikate. Odlučiti da li to ostaje u US-3.2 ili postaje poseban story.
3. Potvrditi početni verification status postojećih Insured zapisa.
4. Potvrditi da li dozvoljeni NBI za Pending customer treba imati status `Amber`.
5. Definisati polja dodatnih strana, sanctions matching pravilo, način čuvanja attestationa i kada se raniji attestation poništava.
6. Definisati izvor underwriter lokacije i odabrane legal entity za US-3.4.
7. Definisati polja risk locationa i pravila koja se provjeravaju za svaku lokaciju u US-3.5.
8. Potvrditi predložene points i Sprint 3 kapacitet nakon upisa Sprint 2 velocityja.

## Granice scopea

- U Sprintu 3 ne dodaje se role-based authorization za stranice ili API. Workbook planira role i route guards u US-8.1.
- US-3.2 provjerava NBI control outcome; ne implementira kasniji quote/NBI issuance workflow.
- CI nije dio US-3.7; pipeline je u kasnijem backlogu.
- Ovo je refinement backloga. Ne znači da su storyji implementirani ili prihvaćeni.
