export interface SanctionsHit {
  partyKind: 'Insured' | 'AdditionalParty';
  partyId: number;
  partyName: string;
  entryId: string;
  entryName: string;
  reviewReason: string | null;
  reviewedAt: string | null;
}
