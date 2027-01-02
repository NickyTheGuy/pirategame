# Merchant crews and calls

## Try it in PG-Test

Use matching protocol 62 builds. Pick **B → A → 1** in PG-Test.cmd for the English sugar freighter. The picker brings just the chosen trader past your starboard side. The naval ships start on their usual distant patrol. Wait for a hail. Aimed guns and high shots leave her in peace. Put a ball close alongside, hit the crew, rig or hull, or send boarders onto a disabled vessel. The master calls for more sail if the ship can still escape. The crew fire back when their weapons bear. The pilot keeps steering away, even while the naval escorts turn toward the fight.

Try **8 → A → 1** for a Spanish aviso, **6 → A → 1** for a French barque, and **9 → A → 1** for a Dutch galliot. Choose **2** as the last key for an alongside start. The ship's sails are already down. Press **G** to board, then take cargo with **E** after surrender. The player commands their own pirate ship. The normal voyage and the drills share combat and cargo rules.

## Character fitting

The [civilian roster](../Assets/Shipwright/MerchantCrew.cs) dresses the game's 02U master on the EnemyCrew prefab with its original body masks, fitted footwear, portrait, hair tuck, joint weights, hand targets and garment bend corrections. A civilian has the weapon set appropriate to the job. The outfit replaces the military uniform renderer. The same appearance code runs on lazy creation and on preloaded replacements. The [Blender pattern generator](../Tools/TradeTailor.py) cuts twenty merchant-only outfits against the bare 65-bone 02U master. It removes every old garment before generating any new topology. A dedicated woven atlas, low shoes, hose, loose culottes, tied shirts, short jackets, caps, belts and aprons belong to the merchants. Only hair, facial hair and the actual body remain from the character library. Clothing stays on the actor. The naval kit still supplies weapon grips.

### Clothing evidence

- The [London Museum shirt](https://www.londonmuseum.org.uk/collections/v/object-83031/shirt/) and [mended breeches](https://www.londonmuseum.org.uk/collections/v/object-83032/breeches/) show loose, hard-wearing linen at the opening of the period. They informed the full sleeves, gathered waists, patching and roomy slops.
- In Jamaica the [Port Royal excavations](https://nauticalarch.org/projects/port-royal-harbor-excavation/) provide a late seventeenth-century context. [Franklin’s study of the excavation and inventories](https://nauticalarch.org/wp-content/uploads/2016/08/1992_Franklin_Thesis-F831.pdf) records local shoemaking evidence and transcribes a cooper’s goods on printed pages 134–135. Adam Weenan owned shirts, jackets of fustian, different coats and breeches, neckwear, stockings and a hatband. These are a craftsman’s possessions ashore. They suggest articles a working person could acquire in the port. They cannot tell us how often any one article was worn at sea.
- [Personal finds from La Belle](https://www.texasbeyondhistory.net/belle/images/artifacts-personal.html) include leather shoes, buckles and buttons. The 1686 Gulf wreck is a regional comparison. The short coats, apron splits and sleeve shapes are design choices.
- The [Rijksmuseum caps](https://www.rijksmuseum.nl/en/collection/object/Woollen-caps-worn-by-Dutch-whalers--12824a85c38556586d7adaba552bef04) support individual stripes on knitted crowns. These objects came from northern whaling crews. The game uses the headwear detail with lighter work layers for the Caribbean.
- [A Spanish study of shipboard life in the 1500s](https://scielo.isciii.es/scielo.php?lng=es&nrm=i&pid=S2529-850X2020000300007&script=sci_arttext) describes ample garments called *zaragüelles* and red caps. This earlier evidence suggested the full breeches and soft red head covering on Alonso Vera. The form and colour are a choice for this character.
- The [Spanish port view](https://ceres.mcu.es/pages/Main?idt=17&inventary=00016&museum=MAMA&table=FMUS) gives shipyard context. The [Spanish collar at the Met](https://www.metmuseum.org/art/collection/search/156386) is a dress reference for a better-off master. The simplified collar and muted colours are artistic choices. The sources do not establish universal outfits by nationality.

The portraits combine evidence from several decades. England’s Thomas Ward has a belted jacket with turned cuffs, while Jonas Field keeps the cuffs clear of his hands and wears a split leather apron. The Spanish crew includes a master in a falling collar and a hand in a red cap. The French master wears a short brim and contrasting coat facings. Dutch hands have differing crown shapes and bands. Aboard any one ship, differences in money and work would have been important. Nobody has a prescribed national uniform. The recurring roles and the mix of men and women are fictional casting choices. Large watches reuse fitted clothes with additional faces and hair.

From the checkout, run Blender in background mode with `-P Tools/TradeTailor.py -- <path-to-Crew-Bases.blend> Assets/Resources`. Keep the existing model and texture import settings. The resulting FBX is the deformation source for the live wardrobe. The test also checks that every visible garment is the dedicated cut.

The language is a gameplay choice by trading route. This is a simplified representation of crews who could have had many origins. The small island craft without an explicit registry are assigned by route. Use the commission code, independent of length.

| Language | Commissions | Master | Other civilian looks |
|---|---|---|---|
| English | 01B, 02A, 04A–B, 05A–B, 07A–B, 11A–B, 12A, 13A–B | Thomas Ward | Ned Pike, Jonas Field, Will Fry, Bess Cole |
| Spanish | 03A–B, 08A–B, 10A–B, 15A–B | Diego Ríos | Alonso Vera, Baltasar Gil, Mateo Paz, Inés Vega |
| French | 02B, 06A–B, 12B | Étienne Le Roy | Luc Martin, Rémy Picard, Yves Le Goff, Anne Morel |
| Dutch | 01A, 09A–B, 14A–B | Pieter de Wit | Jan Vos, Willem Smit, Dirk Bakker, Lijsbeth Kok |

## Voice direction

Each registry has two ElevenLabs speaking parts, a master and a deckhand. The twenty outfits share eight speaking parts. These are original scripted lines performed with distinct library voices in Eleven v4. The modern regional readings approximate a busy working deck. The naval patrol uses its existing recordings.

- The master's greeting asks where a ship has come from. The master gives short orders meant to carry across the deck. The English direction draws on the subjects in [John Smith's sea manual](https://www.huntington.org/collections/lib-64668) and the range of historical speech discussed in [Ship English, chapter 2](https://admin.library.oapen.org/bitstream/handle/20.500.12657/24891/1005213.pdf?sequence=1#page=33). A single reconstructed accent would overstate the evidence.
- The Spanish officers address several hands together. Handling sail and the direction of movement are kept distinct, as in the [study of the 1696 maritime vocabulary](https://ifc.dpz.es/recursos/publicaciones/26/50/038nieto.pdf#page=12).
- The French master calls for full sail. [The Académie's 1694 entry for voile](https://www.dictionnaire-academie.fr/article/A1V0121-06) records the nautical wording for setting and carrying sail.
- The Dutch order to put on all sail follows [Wigardus à Winschooten's Seeman, 1681](https://www.dbnl.org/tekst/wins001seem01_01/wins001seem01_01.pdf#page=23). The deckhand changes from a conversational work warning to a projected alarm.

The [24 mono recordings](../Assets/Resources/TradeVoices) use the crew mixer, positional falloff, short fades and individual gain adjustments. The WAVs are 48 kHz in Git LFS. Generated for Pirate Game using the director's ElevenLabs account. Project and applicable service terms apply. Keep the private generation manifest and account details outside the repository.

| Cue | English | Spanish | French | Dutch |
|---|---|---|---|---|
| Hail | Good morrow, neighbours! What ship is that? | ¡Buenos días! ¿De dónde viene el navío? | Ohé, du navire ! D'où venez-vous ? | Goede reis, schipper! Vanwaar komt ge? |
| Work | Mind that cask, lad. Softly now. | Con tiento, que se nos va la carga. | Doucement avec ce tonneau, l'ami. | Voorzichtig met dat vat, maat. |
| Flee | Up with the topsails! Give her all she'll bear! | ¡Largad las velas! ¡Que no nos alcancen! | Toutes voiles dehors ! Qu'ils ne nous rattrapent pas ! | Alle zeilen bij! Laat ze ons niet inhalen! |
| Board | They're coming aboard! To the rails! | ¡Nos abordan! ¡A la borda! | Ils montent à bord ! Aux armes ! | Ze komen aan boord! Te wapen! |
| Hold | Hold the waist! Keep them from the hatch! | ¡Defended la escotilla, muchachos! | Tenez bon, les gars ! Gardez l'écoutille ! | Houd stand, mannen! Bewaak het luik! |
| Yield | Quarter! We yield! | ¡Cuartel! ¡Nos rendimos! | Quartier ! Nous nous rendons ! | Genade! We geven ons over! |

## Checking the rifle grip

The fired-on crew uses the same weapon rig as the naval watch. The supporting wrist stays on the fitted fore-end as the elbow comes under the barrel. The wrist can slide along the wood during the raise. The loading hand releases the trigger for the cartridge and rod. Short shirt cuffs end above the elbow so they follow the upper arm when aiming.

The merchant fitting pass now samples all twenty actors at level, high and low aim. It checks a complete reload, the next aim, melee weapons and disarming. The pictures named `PG-Test-Grip-*` and `PG-Test-Lock-*` show each side of the stock. Run `-solo -watchFit` for the same aimed wrist check on both naval fleets at all three weapon grades. The original `-solo -rifleFireTest` checks the opening and second volley from a live ship. The limits are 15 mm at the fore-end, 2 mm at the trigger wrist and 3 mm at the ramrod. Camera review complements the joint measurements.

## Encounter checks

- A close miss uses the projectile segment that actually flew. The test checks the hull's width at each station with a three-metre margin from just below the waterline to four metres above deck. A hit above this strip on a mast or sail counts too. The naval formation retains its own alarm. An escaping merchant uses sail health, flooding, wind and helm limits. After 18 seconds clear of incoming fire and beyond 180 metres, it resumes its route.
- The dedicated server remembers the responsible company. Only hull movement, the alarm and the existing combat data travel to clients. A new commission starts at peace.
- Run `-solo -warshipTest -merchantTest -merchantGuns` for master fitting, calls, quiet passes, near misses, movement, damage, return fire, both boarding approaches, cargo access and replacement. Use the [merchant voyage tests](merchant-voyages.md) for solo and loopback surrender and cargo delivery.
