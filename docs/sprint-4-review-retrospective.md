# Sprint 4 — Review i Retrospective

## Sprint Goal

Omogućiti underwriteru da za postojeći submission kreira i uporedi quote opcije, vidi pricing metrike, zatraži odobrenje za limit iznad svojih ovlasti i radi s listom ponuda bez osvježavanja stranice.

## Sprint Review

Za demo pripremi submission s provjerenim klijentom, odobrenim brokerom, dozvoljenom legal entity, lokacijom u BA i potvrđenom sanctions provjerom. Tako se jasno vidi rezultat koji dolazi od underwriting authority kontrole.

| Story | Šta pokazati | Očekivani rezultat |
| --- | --- | --- |
| US-4.1 | Kreiraj renewal quote. Za provjeru server validacije pošalji i zaseban zahtjev s negativnim premiumom. | Validan POST vraća `201`, quote je spremljen, a log bilježi `QuoteCreated`. Negativni premium vraća `400` prije handlera. |
| US-4.2 | Unesi expiring premium 12.000, novi premium 13.200, limit 6.500.000 i deductible 10.000. Zatim pokušaj override bez razloga, pa upiši razlog i spremi override na 5%. | Technical price je 58.410, benchmark 64.900, izračunati rate change 10%. S razlogom se sprema override 5% i prikazuje se kao primijenjeni rate change. |
| US-4.3 | Za istu opciju prikaži Quote i Bind kontrole, klikni **Refer**, pa na **Demo referrals** odobri limit do 7.000.000 kao demo approver. Ponovo provjeri Bind. | Lejlin limit je 5.000.000. Authority daje `Amber` na Quote i `Failed` na Bind prije odobrenja. Nakon odobrenja authority daje `Passed` za tu opciju. Ukupni Bind i dalje zavisi od ostalih kontrola. |
| US-4.4 | U Network tabu prati POST i GET liste quoteova. Za kontrolisani prikaz kašnjenja koristi simulirani prvi GET koji vraća prethodni sadržaj liste. | POST potvrđuje upis u PostgreSQL. Dok GET iz MongoDB-a još nema novi zapis, UI prikazuje **Updating**. Sljedeći GET s očekivanim ID-jem uklanja poruku. |
| US-4.5 | U detaljima quotea dodaj dvije opcije i u kontrolisanom demo scenariju odbij jednu. Otvori **Kontrole** za spremljenu opciju. | Obje se odmah pojave kao **Saving**. Odbijeni red nestaje uz poruku, uspješni ostaje i prelazi iz **Updating** u spremljeno stanje kad ga vrati MongoDB. Kontrole se prikazuju za odabrani ID opcije. |

Na reviewu zabilježiti mentorov feedback uz konkretni scenario. Prijedlog za diskusiju je koliko su korisniku jasne poruke **Saving**, **Updating** i greška uz red koji nestane.

### Rezultati probnog demoa

Probni API demo izveden je 3. decembra 2026. u privremenim Docker kontejnerima s PostgreSQL šemom i sintetičkim podacima.

- Negativan premium vratio je `400`. Renewal quote vratio je `201` dok je MongoDB bio pauziran. Odgovor je sadržao technical price 58.410, benchmark 64.900 i rate change 10%.
- Authority je vratio `Amber` na Quote i `Failed` na Bind prije odobrenja. Nakon odobrenja s headroomom authority je na Bind vratio `Passed`.
- Nakon nastavka MongoDB-a, quote se pojavio u listi. Dodatno su u projekciji potvrđeni override od 5% i ID nove opcije. Neispravna opcija vratila je `400`, a projekcija je zadržala samo prvu i uspješno spremljenu drugu opciju.
- Ranija browser provjera sa simuliranim API-jem potvrdila je **Saving**, **Updating** i uklanjanje samo odbijene opcije pri dva paralelna zahtjeva. U prvom pokušaju probnog API demoa, GET prema pauziranom MongoDB-u nije odgovorio unutar 10 sekundi. To je odvojeno od browser scenarija u kojem MongoDB uredno vraća staru verziju liste.

## Sprint Retrospective

Odabir se oslanja na dva poboljšanja koja smo razradili tokom Week 4 lekcije. Provjere grešaka radimo odmah po implementaciji, a kritični tokovi dobijaju ponovljive automatizovane provjere.

| Akcija za Sprint 5 | Vlasnik | Kada i kako provjeravamo |
| --- | --- | --- |
| Provjeriti uspješan i neuspješan scenario čim je relevantni story spreman za provjeru. | Muhamed | Prije svakog relevantnog Sprint 5 PR-a upisati izvršene korake i ishod u **Kako provjeriti**. Za asinhroni Bind obuhvatiti prikaz stanja dok se čeka i ishod odbijenog zahtjeva. |
| Automatizovati provjere za sprečavanje dvostrukog Bind-a i za cijeli uspješan Bind tok. | Muhamed | U US-5.2 testirati da duplikat poruke ne kreira drugu policu. U US-5.6 izvršiti integration test s PostgreSQL-om i RabbitMQ-om koji provjerava `Bound` i stanje u bazi. Na kraju Sprinta 5 pokazati rezultate oba testa. |

## Status

Demo koraci i radnje za Sprint 5 su zapisani. Review s mentorom i njegov feedback evidentirati nakon održanog sastanka.
