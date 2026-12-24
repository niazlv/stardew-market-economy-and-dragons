# Multiplayer

Every player needs the mod, in the same version. The market, the story and the save live on the farm host; each guest has a copy that the screens are drawn from. Single player runs the same code as a host with no guests.

## Who owns what

| | Shared farm wallet | Separate wallets |
| --- | --- | --- |
| Business (depot, workshops, restaurant, shares, brand, orders, taxes, Club) | one for everyone | each has their own |
| Spouse, friends and their [businesses](family.md) | each has their own, income goes to the common wallet | each has their own |
| Market, prices, news, the six firms | common | common |
| [Dragon](story.md), defense | common to the farm | common to the farm |

- In code, `Market.Me` is the business of whoever the call is made for. The main business is `State.Player` (the same one as in older saves), the others are `State.Partners[player id]`.
- When the farm switches from separate wallets to a shared one, the businesses merge into the main one. Switching back, guests start with empty ones.
- A player who is offline, with separate wallets, has their business run on autopilot: workshops and restaurant keep working, order and bill deadlines wait, and no audit starts.

## Trading

- One market for all: a neighbor dumps a lot and the price falls for you too. A feed names the big deals.
- The market gets 15% deeper for each guest. Guests produce more than that, so it is still easier to flood together.
- Shares: each firm has 1,000 for the whole valley, and players snatch them from one another. Whoever holds more than half is in charge.
- **Neighbors** is a tab that exists only in multiplayer: the players' businesses by wealth and weekly revenue, the joint deal, the notice board and the feed.
- **Joint contract**, 5 to 12 days after the last one: a big order. Everyone delivers what they can and is paid at once; fill it in time and a bonus is split by contribution, a bigger one if everyone did at least their share. It exists with a shared wallet too, counted per person.
- **Tender** (separate wallets only): one order for all, each delivering for themselves. The first to deliver it all takes the bonus, or else whoever delivered most by the deadline, if that is at least half. Every delivery is paid at once.
- **Notices** (separate wallets only, with a depot): "buy" and "sell" between players. The goods or money are held by the exchange, which takes 2% from whoever receives money. Up to four notices each, for 7 days.
- **Letter to the tax office** (separate wallets only): an anonymous report on another player's business. Your handwriting may be recognised, and then everyone sees your name. The host can turn this off.

## The dragon

- Raid strength is measured by the wealth of all businesses together. Tribute is pooled: each chips in what they like, and once it's all there the dragon leaves. If it isn't enough, everyone gets their contribution back, however the chapter ends.
- Losses hit each business's depot and wallet, and recovered loot goes back where it was taken from. Defense upkeep is split in proportion to wealth; each business insures itself.

## Fights in the lair

Everyone can fight the same boss at the same time. Whoever comes to the seal first starts the fight, and others can join while it lasts.

- The boss's health is based on the average strength of the fighters, plus 70% for each fighter after the first. It picks its target every 6 to 10 seconds: more often whoever hurts it most, or whoever hides farthest away.
- Passing out or leaving takes only you out of the fight. The others carry on, and the boss keeps its wounds.
- Everyone who landed a hit or stayed for a third of the fight gets their own set of trophies. If your connection drops before the end, they wait for you.
- While someone is fighting, nobody can pay the dragon off behind their back.

From the second phase on, with two or more fighters, each boss has a trick saved for teams:

| Boss | What happens | How to save each other |
| --- | --- | --- |
| Mother Dough | someone gets stuck in a lump of dough | break the lump before it sets, or she eats it and heals |
| Ashton | an ember settles on someone and is about to blow | they run to the meltwater puddle, the rest keep away |
| Mr. Tithe | two players share a chain | run in opposite directions, while others distract him |
| Old Rime | someone is frozen in a block of ice | smash it from the outside |
| Goldfang | he whispers a price to each of you | if everyone refuses he is stunned; whoever takes the gold is out until morning |

## Raids

A raid is shared as well: one fire, one gang of thieves, one set of ice hearts. Whoever comes late sees what is left. It gets 60% bigger for each player after the first, and there is work for more than one pair of hands:

- **Slimes** come from two sides. In a reckoning a mother slime comes too: hit her together or she splits.
- **Fire:** barrels run dry, and you can pour water from your can into a friend's.
- **Thieves** use several exits. A dropped sack lies on the ground until somebody picks it up, and a ringleader has to be hit by turns.
- **Ice hearts** crack twice as fast when two players strike the same one.

The host's game decides what burned, broke or got away. A guest's own hits and splashes show at once and are confirmed a moment later.

Fights and raids need the mod, in the same version, on every player's computer. Otherwise they are off for everyone, and the host is told who and why. Split screen turns them off too. The host can switch them off in the settings.

## Network

- A guest never changes its copy on its own. A screen asks the exchange for a deal: on the host it happens at once, on a guest it goes to the host as a message and the answer comes back. The host moves the money, once and in one place (`Ledger`).
- The host sends guests only the goods and sections that changed.
- In fights and raids the host sends a snapshot of the scene about eight times a second; between snapshots guests run the same code and are corrected by the next one (`Mirror`).
- At night the host works out shipping prices from everyone's bins and sends them before the game starts selling. If the message doesn't arrive, a guest uses its own figures.

In multiplayer the farm host's settings apply.
