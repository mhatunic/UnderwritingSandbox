# Technical debt

## Broker check koristi fiksni region EUROPE

- **Trenutno stanje:** API koristi `EUROPE` pri svakoj provjeri broker approvala.
- **Posljedica:** Kontrola može provjeriti odobrenje brokera samo za `EUROPE`.
- **Naredni korak:** Kad dogovorimo odakle dolazi region za ovu kontrolu,
  proslijediti ga broker checku umjesto fiksne vrijednosti.
- **Kada:** Pri uvođenju podrške za više regiona.
