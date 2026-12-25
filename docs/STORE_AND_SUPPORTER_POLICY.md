# Store and voluntary support policy

## Economy
- Credits are earned through play and remain the primary currency for gameplay progression.
- Credits can buy ordinary cosmetics, including hair, beards, moustaches, uniforms and vehicle paint.
- Premium purchases are optional and must never grant combat power, weapon damage, health, armor, movement speed, exclusive gameplay access or stronger vehicles.
- No loot boxes, paid random rewards, pay-to-win upgrades or paid consumables.

## Premium catalogue
All premium catalogue entries are cosmetic-only:
1. Optional supporter pack: profile supporter emblem, profile frame, lobby greeting animation and a cosmetic nameplate.
2. Cosmetic uniform/accessory bundles that do not conceal faction identification or change hitboxes.
3. Vehicle paint and purely decorative markings.
4. Additional hairstyles, facial hair and lobby emotes.

The ordinary credit shop remains available to every player. Premium items must not replace the credit path for the core appearance options.

## Payment and entitlement security
- Android payments must use Google Play Billing.
- A successful client-side purchase callback is not proof of payment.
- The game server must validate purchase tokens with Google Play Developer API before granting an entitlement.
- Purchase tokens must be associated with the authenticated game account and processed idempotently to prevent duplicate grants.
- Entitlements and credit balances must be persisted server-side across sessions and devices.
- Restore-purchases must recover previously validated entitlements.
- Refund/revocation notifications must remove or suspend the corresponding premium entitlement where applicable.
- Never ship service-account credentials or purchase-validation secrets in the Android client.

## Release gate
Do not display a working real-money purchase button or claim that a donation has been accepted until Billing, server receipt validation, persistence, restore and refund handling are implemented and tested. Until then, the supporter catalogue may be shown as a planned feature only, with no payment collection.

## Player-facing transparency
Clearly show the real price and currency supplied by Google Play before confirmation. State that purchases are optional and cosmetic-only. Do not use misleading countdowns, pressure prompts or confusing purchase flows.
