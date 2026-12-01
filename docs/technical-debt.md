# Technical debt

## Broker check koristi fiksni region EUROPE

- **Trenutno stanje:** API koristi `EUROPE` pri svakoj provjeri broker approvala.
- **Posljedica:** Kontrola može provjeriti odobrenje brokera samo za `EUROPE`.
- **Naredni korak:** Kad dogovorimo odakle dolazi region za ovu kontrolu,
  proslijediti ga broker checku umjesto fiksne vrijednosti.
- **Kada:** Pri uvođenju podrške za više regiona.

## Renewal koristi ručno uneseni expiring premium

- **Trenutno stanje.** U US-4.2 korisnik označi quote kao renewal i ručno unese premium police koja ističe.
- **Posljedica.** API može provjeriti iznos, ali nema vezu s prethodnom policom iz koje bi potvrdio iznos.
- **Budući user story.** Korisnik odabere prethodnu policu. Backend provjeri da pripada istom klijentu i da je podobna za obnovu, preuzme njen premium i na quoteu sačuva ID police i iznos korišten za izračun rate changea.
- **Kada.** Razmotriti nakon uvođenja zapisa o policama u Bind workflowu ili dogovora o izvoru podataka za postojeće police.
