# ADR 0001 — Branching strategy

## Kontekst

Radimo u sedmičnim sprintovima. Želimo da mentor može pregledati
svaku funkcionalnost zasebno prije nego što promjena uđe u main.

## Odluka

Koristimo main kao zajedničku granu. Za svaku smislenu promjenu
otvaramo kratkotrajnu feature granu iz ažuriranog maina.

Kad je promjena spremna, pushamo feature granu i otvaramo Pull Request
prema mainu. PR opisuje šta se promijenilo, koji user story pokriva
i kako provjeriti ponašanje. Prije mergea radimo code review
i rješavamo blokirajuće komentare.

## Posljedice

Male grane i PR-ovi olakšavaju pregled i čestu integraciju.
Ako review traži ispravku, novi commit pushamo na istu feature granu,
čime se ažurira postojeći PR.
