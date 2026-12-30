import { Pipe, PipeTransform } from '@angular/core';

// Translate only system feedback. Customer names, comments and stored evidence stay verbatim.
const messages: Record<string, string> = {
  'Akcija ne odgovara tipu zadatka.': 'This action does not match the task type.',
  'Demo approver nema ovlasti za pregled zahtjeva.': 'The demo approver cannot access this request.',
  'Demo korisnik nema ovlasti za ovu odluku.': 'The demo user cannot make this decision.',
  'Dosje nema evidentiranih post-bind zadataka.': 'No post-bind tasks recorded on this file.',
  'Identifikator sanctions podudaranja nije ispravan.': 'Invalid sanctions match identifier.',
  'Limit quote opcije mora biti veći od nule.': 'The option limit must be greater than zero.',
  'Lista quoteova trenutno nije dostupna.': 'Quotes currently unavailable.',
  'Odaberi quote opciju za provjeru ovlasti.': 'Select an option to check underwriting authority.',
  'Opcija nije dodana': 'Option not added',
  'Opcija nije pronađena za ovaj quote.': 'Option not found for this quote.',
  'Ovo podudaranje više nije aktivno na submissionu.': 'This sanctions match is no longer active.',
  'Pošalji PDF kao multipart/form-data.': 'Upload a PDF as multipart form data.',
  'Quote nije kreiran': 'Quote not created',
  'Quote nije pronađen za ovaj submission.': 'Quote not found for this submission.',
  'Quote opcija ili referral nije pronađen.': 'Quote option or referral not found.',
  'Quote opcija nije pronađena za ovaj submission i quote.': 'Option not found for this submission and quote.',
  'Razriješi sva sanctions podudaranja prije potvrde.': 'Resolve all sanctions matches before confirming.',
  'Samo klijenta koji čeka provjeru možeš označiti kao provjerenog.': 'Only pending customers can be verified.',
  'Sanctions provjera se promijenila. Osvježi podatke prije potvrde.':
    'Sanctions review has changed. Refresh before confirming.',
  'Submission je izmijenjen. Učitaj najnoviju verziju prije ponovnog snimanja.':
    'Submission updated. Load the latest version before saving again.',
  'Submission nije pronađen.': 'Submission not found.',
  'Submission za odabranu opciju više nije dostupan.': 'Submission unavailable for the selected option.',
  'Upload zahtjev nije ispravan.': 'Invalid upload request.',
  'Udio osiguravača i maksimum moraju biti ispravno konfigurirani.':
    'Check the configured insurer share and maximum line size.',
  'Approval za odabrani region nije evidentiran.': 'No broker approval recorded for the selected region.',
  'Authority limit underwritera nije konfigurisan.': 'Underwriting authority limit has not been configured.',
  'Authority provjera se primjenjuje na Quote i Bind.': 'Authority checks apply at Quote and Bind.',
  'Broker je odobren za odabrani region.': 'Broker approved for the selected region.',
  'Broker nije odobren za Europe. Potrebna je provjera prije nastavka prema bindu.':
    'Broker not approved for Europe. Review before Bind.',
  'Broker nije odobren. Nastavak nije dozvoljen u ovoj fazi.':
    'Broker not approved. You cannot proceed at this stage.',
  'Broker nije pronađen u evidenciji.': 'Broker not found.',
  'Klijent je provjeren.': 'Customer verified.',
  'Klijent čeka provjeru. Quote ili Bind ne može nastaviti.':
    'Customer verification pending. Quote and Bind are blocked.',
  'Kontrolu trenutno nije moguće završiti. Pokušajte ponovo.': 'Unable to complete this check. Try again.',
  'Licensing pravilo za ovu kombinaciju nije evidentirano.': 'No licensing rule found for this combination.',
  'Licensing provjera se ne primjenjuje na ovu kombinaciju.': 'Licensing does not apply to this combination.',
  'Limit opcije je već pokriven ovlastima ili odobrenjem.':
    'The option limit is already covered by authority or approval.',
  'Limit prelazi ovlasti underwritera. Pošalji quote na referral.':
    'Limit exceeds underwriting authority. Refer the quote for approval.',
  'Limit prelazi ovlasti underwritera. Za Bind je potrebno važeće odobrenje.':
    'Limit exceeds underwriting authority. Approval is required for Bind.',
  'Limit prelazi vlastite ovlasti, ali važeće odobrenje pokriva ovu opciju.':
    'The limit exceeds personal authority but an approval covers this option.',
  'Limit quote opcije je unutar ovlasti underwritera.': 'The option limit is within underwriting authority.',
  'Lokacija underwritera nije evidentirana.': 'Underwriter location not recorded.',
  'Lokacija underwritera nije odobrena za odabranu legal entity.':
    'Underwriter location not approved for the selected legal entity.',
  'NBI je dozvoljen. Klijent mora biti provjeren prije obavezujućeg Quotea ili Binda.':
    'NBI allowed. Verify the customer before a binding quote or Bind.',
  'Na submissionu nije naveden predloženi osiguravač.': 'No proposed insurer on this submission.',
  'Naš udio u limitu je unutar maksimalne linije.': 'Our share is within the maximum line size.',
  'Nema nerazriješenih podudaranja sa sanctions listom.': 'No unresolved sanctions matches.',
  'Nije evidentirano je li quote za obnovu postojeće police.': 'Renewal status is missing.',
  'Odaberi quote za Bind provjeru.': 'Select a quote for Bind checks.',
  'Odabrana opcija ponude više nije dostupna.': 'The selected quote option is no longer available.',
  'Odobreni iznos prelazi ovlasti approvera.': 'The approved amount exceeds the approver’s authority.',
  'Odobreni limit mora pokriti zatraženi i trenutni limit opcije i imati najviše dvije decimale.':
    'Enter a limit covering both the requested and current option limits with at most two decimals.',
  'Ovaj referral je već odobren.': 'This referral has already been approved.',
  'Override je dostupan za renewal s izračunatim rate changeom.':
    'Overrides require a renewal with a calculated rate change.',
  'Provjera maksimalne linije primjenjuje se na Quote i Bind.': 'Maximum line size applies at Quote and Bind.',
  'Quote ima sve potrebne pricing metrike za Bind.': 'All pricing metrics required for Bind are available.',
  'Quoteu nedostaje technical price ili benchmark price.': 'Technical price or benchmark price is missing.',
  'Rate change je u međuvremenu promijenjen. Provjeri spremljenu vrijednost prije nove izmjene.':
    'Rate change updated. Review the saved value before editing again.',
  'Referral je u međuvremenu odobren. Osvježi podatke.': 'Referral already approved. Refresh to see changes.',
  'Region provjere nije definisan.': 'Check region not specified.',
  'Sanctions provjera je potvrđena i nema nerazriješenih podudaranja.':
    'Sanctions review confirmed. No unresolved matches.',
  'Sanctions provjera se primjenjuje na Quote i Bind.': 'Sanctions checks apply at Quote and Bind.',
  'Status provjere klijenta nije evidentiran.': 'Customer verification status unavailable.',
  'Submission nema sačuvanih lokacija rizika.': 'No risk locations saved for this submission.',
  'Underwriter može ugovarati osiguranje na odabranoj legal entity.':
    'Underwriter licensed for the selected legal entity.',
  'Važeće odobrenje pokriva limit quote opcije.': 'Current approval covers this option limit.',
  'Za renewal su potrebni expiring premium i rate change.':
    'Renewal requires expiring premium and rate change.',
  'Prije Binda potvrdi pregled trenutne sanctions provjere.':
    'Confirm the latest sanctions review before Bind.',
  'Završi otvorene post-bind zadatke prije zatvaranja dosjea.':
    'Complete all open post-bind tasks before closing the file.',
  'Za ovu opciju već postoji referral koji čeka odobrenje.': 'A referral is pending for this option.',
  'PDF dokument može imati najviše 5 MiB.': 'The PDF must not exceed 5 MiB.',
  'Dokument nema PDF zaglavlje.': 'The document has no PDF header.',
  'Dokument mora imati ispravan naziv i nastavak .pdf.': 'Use a valid file name ending in .pdf.',
  'Isteklo je vrijeme za obradu Bind zahtjeva.': 'The Bind request timed out.',
};

@Pipe({ name: 'englishMessage' })
export class EnglishMessage implements PipeTransform {
  transform(message: string | null | undefined): string {
    if (typeof message !== 'string') return '';
    const prefix = message.match(/^[A-Z_]+: /)?.[0] ?? '';
    const body = message.slice(prefix.length);
    if (Object.hasOwn(messages, body)) return prefix + messages[body];
    return (
      prefix +
      body
        .replace(/^Lokacija u (\S+) prolazi sandbox provjeru\./, 'Location in $1 passed the sandbox check.')
        .replace(
          /^Lokacija u (\S+) je blokirana sandbox pravilom\./,
          'Location in $1 is blocked by sandbox rules.',
        )
        .replace(/^Lokacija u (\S+) traži dodatni pregled\./, 'Location in $1 requires further review.')
        .replace(/^Sandbox pravilo za državu (\S+) nije evidentirano\./, 'No sandbox rule recorded for $1.')
        .replace(
          /^Naš udio u limitu (.+) premašuje maksimalnu liniju (.+)\./,
          'Our share $1 exceeds the maximum line size $2.',
        )
        .replace(/^Potrebno je razriješiti podudaranja:/, 'Resolve the following matches:')
        .replace(
          /^Maksimalna linija nije konfigurisana za osiguravača/,
          'Maximum line size is not configured for insurer',
        )
        .replace(/ je obavezan\./, ' is required.')
        .replace(/ mora biti veći od nule\./, ' must be greater than zero.')
        .replace(
          / može imati do 16 cijelih cifara i dvije decimale\./,
          ' allows up to 16 integer digits and two decimal places.',
        )
        .replace(
          /^.+ jer kontrole za Quote imaju rezultat Failed\..+/,
          'Quote controls failed. Refresh the submission and review the results.',
        )
    );
  }
}
