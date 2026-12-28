# Keelmarks and the Shipwright

## Try it in a private voyage

At the pier or aboard your own moored boat, open **K → Shipwright → Paint shop**. A new collection has one welcome Keelmark. Choose a case. Use the hull arrows, **Turn** and **Detail** to preview a design. **Roll** asks for confirmation. You receive one random finish from the case. The preview cannot select the outcome. You can cancel or browse away before confirming.

Open **My finishes** to equip or remove a design. The captain sets the paint on the shared hull. A visitor can look through their own collection. The captain's choice gives visitors no ownership. Standard colors still work. Choosing one clears the case design. A finish has no effect on speed, recovery, equipment or difficulty.

One drawing fits 18 progression hulls and the five collection models. The 1,000 catalog entries use 25 engraved motifs, each with four seals, in ten palettes. They range from a simple bootstripe to bathymetric lines, gilded compass work and aurora ribbons. The finished boat retains the original surface grain under its pigment and foil. Angle and scale come from the hull's local coordinates. The highest rigs use a sail-sized crest.

## See a finish underway

Choose **Sea trial** in **Cases** or **My finishes**. Change hull with the arrows. **Turn** rotates by 45 degrees. **Light** cycles the clear morning, lantern light and a passing squall. **Previous** and **Next finish** keep the same hull and view. Freeze the water with **Pause** or restart it with **Play**. The reduced motion setting starts the trial paused. **Back to finishes** restores the shop.

The view renders the actual selected hull, its fittings and a reflection in a separate preview. It works before a draw and never spends marks. It does not change the weather on deck.

## Earn at sea

| Completed job | Chance of one mark |
| --- | ---: |
| Early dive quest, Stillwater repair, marine research order | 5% |
| Dive quest from the 25 m band | 12% |
| Three-trace charter, opening a drowned city, first crest of each guardian | 18% |

Only a qualifying completion gives an attempt. The collection records misses too. Replaying a completion or receiving a repeated packet cannot reroll it. Skipped progress while a visitor is offline is not paid retroactively. These are initial balance values for playtesting.

| Grade | Designs per case | Combined odds | Per design |
| --- | ---: | ---: | ---: |
| Deck | 40 | 56% | 1.4% |
| Coastal | 28 | 28% | 1% |
| Deep | 20 | 12% | 0.6% |
| Abyssal | 8 | 3% | 0.375% |
| Legendary | 4 | 1% | 0.25% |

One mark opens one case. Earned duplicates return the mark. Each case closes at 100 owned finishes. No time limits, player transfers, trading or cash-out. The separate case preview and random draw are inspired by [Toram Online's payment and chest guide](https://en.toram.jp/faq/category/?type=payment). All boat artwork, names, prices and odds are specific to this project.

## Collection storage

The earned collection is a separate file under **Application.persistentDataPath/Keelmarks**, keyed by the current Steam identity or by the local profile when Steam is absent. A temporary file and previous copy protect writes. Deleting an expedition or changing boats leaves this file intact. A different PC needs a separate transfer of the earned collection. Removing all application data can delete it. It is local playtest data and has no authority over the Steam inventory.

## Commerce is disabled

The seven proposed packs are visible for review. This build cannot charge a player. It does not include a partner ID or publish an inventory. Do not use real money to test this branch.

| USD | Steam Keelmarks | USD per roll |
| ---: | ---: | ---: |
| $4 | 2 | $2.00 |
| $10 | 5 | $2.00 |
| $15 | 8 | $1.88 |
| $20 | 11 | $1.82 |
| $70 | 40 | $1.75 |
| $100 | 60 | $1.67 |
| $200 | 125 | $1.60 |

The [offline schema generator](../../ArtSource/Fleet/keel_inventory.py) describes one mark, seven bundles, ten weighted pools, 1,000 finishes and 1,000 duplicate recipes. A Steam duplicate recipe requires two Steam copies and returns one copy plus a Steam mark. Earned items cannot create Steam inventory. The adapter checks the signed-in owner, partner app, catalog and USD price before initiating checkout. A callback alone cannot credit a local sale. All purchases and paid exchanges require the real partner inventory to confirm delivery.

Before any release, review item definitions and random-item availability for the intended markets, check the actual overlay in an approved test environment, then exercise cancellation, lost connection, reconnect, account switch, delayed grants, price changes and duplicate exchanges. Verify checkout and account restoration on separate installations. No partner service was configured for this change. See [Valve's schema](https://partner.steamgames.com/doc/features/inventory/schema) and [Steam Inventory API](https://partner.steamgames.com/doc/api/ISteamInventory).
