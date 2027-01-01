# Shared voyages

Use the [LAN setup](../README.md#multiplayer-setup) with matching builds. Each captain starts aboard a T1 Red Jackal. Ships share the same ocean and patrol. You can see another ship within 600 metres and sail alongside it without joining its crew. This is cooperative PvE. Other player ships are not boarding targets.

## Friends and crew

1. Open **B → Friends**. Share your six-digit code with someone on this server. Type their code on that page and send a request. One request and one acceptance establish the friendship.
2. The captain chooses **Invite to crew**. The invited captain must be sailing alone, apart from hired hands. They choose **Join crew** to come aboard. Neither ship can be in a boarding. Release your own station and put down any cargo before moving.
3. The visitor brings their personal pack. Hires, cargo and the sea chest stay with each ship. A visitor uses no hire slot and can take an available station. The visitor's ship waits off the active ocean.
4. Use **Return to my ship** to resume your own voyage. If the captain disconnects, visitors return to their own ships.

Captains can open **B → Ships** on foot. Leave stations, put down carried cargo and finish boarding before switching. T2–T9 are available without purchase in this build. See [fleet capacities](fleet-dock.md#arm-and-crew-your-ship) and [boarding morale](boarding.md#morale).

## Profiles

The server stores profiles, [pieces of eight](pieces-of-eight.md), friend codes, pending requests and friendships in `Crew-<port>.json` in Unity's persistent data folder. Each client keeps a private identifier in PlayerPrefs for that server address and port. Share only the public friend code. A second simultaneous window on the same machine uses a separate profile. Use a consistent server address and launch order when testing on one computer.

Ships, crew invitations, hired hands and voyage inventory last for the connection. Reconnecting starts a fresh T1. There is no account recovery or internet authentication. Use a trusted LAN. Each ship has its own damage and deck simulation. The shared patrol currently concentrates fire on one occupied ship at a time. Nearby crews have simplified sailors and sails. You can see a sailor holding a compass, hammer or lit lantern from another ship.

## Repeatable checks

Run a fresh loopback server and two Windows clients from separate working directories, all with the same flag. Use a dedicated test port. A headless server runs the Windows player with `-batchmode -nographics -server -bind 127.0.0.1 -port 7891`. Each client uses `-connect 127.0.0.1 -port 7891`.

- Add `-companyTest` to all three commands. The captains check each other’s hammer and lantern from separate ships, then check both compass needles against north. Each takes the wheel, raises sail and observes both ships moving. The first client cycles through T2–T9, checks a full T9 watch, then returns to T2. The clients establish a friendship, join one crew and separate again. Repeat on the same port to reuse the friendship. Test profiles use Unity's temporary cache and separate client identifiers.
- For [morale checks](boarding.md#pg-test-morale-checks), use `-moraleTest -classicPatrol` in place of `-companyTest`. Try each of the three loss flags separately. Each client must log the same outcome. For a manual solo trial with bars, use `-solo -boardingDrill -moraleBars`.
- Original shared-deck diagnostics such as `-boardingTest` and `-reviveTest` stage their own crew. Launch without test flags for ordinary multiplayer.
