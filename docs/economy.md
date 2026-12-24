# How the economy works

This is the rule book for the exchange of Valley Exchange: what moves a price and where your money can go. The core lives in `src/Core`; the numbers below come from there.

See also: [the story](story.md), [taxes](taxes.md), [family](family.md), [multiplayer](multiplayer.md), [development](development.md).

## Stock and price

Every good has a **stock** on the market's shelves, counted in days of normal demand. Rivals and you fill it, buyers eat it. The price is a multiplier on the game's normal price:

`price = exp(bias - 0.06 × stock)`, kept between 0.25 and 3.5.

`bias` is today's demand: news, ads and a little noise. One extra day of demand on the shelves knocks about 6% off the price.

**Market depth** is how much gold's worth of a good the valley takes in a day:

`1000 × sector depth × (base price / 100)^0.6 × outlet × depth setting × (1 + 0.15 × guests)`

(base prices under 5 count as 5).

| Sector | Depth |
| --- | --- |
| Artisan goods | 1.7 |
| Animal products | 1.4 |
| Fruit | 1.2 |
| Vegetables, Minerals, Materials, Cooking | 1 |
| Fish | 0.9 |
| Flowers, Forage | 0.7 |
| Monster loot | 0.6 |

A big lot sinks its own price: you are paid the average along the way down, not the price of the first item.

Cheap goods sell out faster and rivals cut their output, so the price climbs back, typically over two or three weeks. Each good has a lag, the time rivals need to react: the crop's growing time (4 to 28 days), 14 for tree fruit, 3 for cooked food, 6 otherwise. Demand also shifts within a sector: a good that is cheaper than its neighbours takes buyers from them.

### Overnight shipping

Everything in every shipping bin goes to market at once, at one average price for the whole lot. Nobody gets to sell first.

### Seasons

Out of season, rivals supply only 0.74 of the usual amount, so a crop costs more: that is what the greenhouse and the cellar are for. In season they supply 1.15 times as much, or 1.25 for a single-season crop. Goods with no season, or all four, are unaffected.

### Supply chains

Processed goods depend on their raw material: a specific item (beer on wheat, cheese on milk) or a whole sector (wine and jelly on fruit, pickles on vegetables). Dear input means less rival output, so the finished good gets dearer too.

### Shops

Shop prices follow the market (there is a setting for this). Goods on the counter cost at least 0.7 of normal, so you can't buy low and resell. Seeds follow the average price of their crop over the last 14 days, more gently: 0.75 to 1.6 times normal.

## The six firms

| Firm | Starting value | How fast it reacts | Business |
| --- | --- | --- | --- |
| Joja Corporation | 2,400,000 g | 1.0 | a bit of everything |
| Zuzu Wine House | 1,200,000 g | 0.7 | orchards, wine, flowers |
| Calico Mining | 1,000,000 g | 0.8 | ore, gems, materials, monster loot |
| Grampleton Fields | 900,000 g | 0.7 | vegetables and grain |
| Meadow Co-op | 700,000 g | 0.8 | milk, eggs, wool |
| Gem Sea Fleet | 600,000 g | 0.9 | fish |

They answer the price with output. If all players together take more than 35% of a sector, a **price war** may break out: rivals pour out 45% more in that sector for a week. It happens at most once in 28 days.

## News

News moves a sector or a single good for a while. Up to four stories run at a time.

| Story | Effect |
| --- | --- |
| Drought on the plains | vegetable supply down |
| Frost in the orchards | fruit supply down |
| Record harvest | one crop's supply up |
| Pests | one crop's supply halved |
| New diet | one crop's demand up sharply |
| Bad rumors | one vegetable, fruit or fish loses demand |
| Wedding season | flower demand up |
| Grand prix winner | one artisan good's demand up |
| Governor's reception | artisan demand up |
| Border closed to delicacies | artisan supply down |
| Farm quarantine | animal product supply down |
| Homespun is in fashion | animal product demand up |
| Storm on the Gem Sea | fish supply down |
| Red tide | fish demand down |
| Tourist rush | cooked food demand up |
| Collapse at Calico mines | mineral supply down |
| Rich vein in the desert | mineral supply up |
| Gems are in fashion | mineral demand up |
| Building boom in Zuzu City | material demand up |
| Herbalists' convention | forage demand up |
| An order from the wizards | monster loot demand up |
| Railway strike | all supply down |
| Downturn in the Republic | all demand down |
| The Republic is booming | all demand up |

The price war is the twenty-fifth. The [story](story.md) and your own shady deals add headlines of their own. The list with strengths and durations is in `src/Core/Catalog.cs`.

## Orders

Buyers offer to take a lot at a locked price above the market, with a quality requirement, a deadline and a penalty.

- Offers are for things you have shipped before or can grow this season. A lot is worth between half a day and two days of market depth.
- The price is 8 to 28% above today's (never counted below 0.95 of normal), plus 5% per required quality step.
- An offer stays open 3 to 5 days. After signing you have 5 to 8 days plus the good's lag. Four signed orders at most.
- The market notices only a third of the volume.
- Finishing an order adds 3 reputation. Failing costs 15% of the undelivered part and 6 reputation.

## Your business

**Brand reputation** (0 to 100) adds up to 12% to your prices. Normal quality keeps it around 25, gold around 60, iridium pulls it to 100. Cheap lots hurt it slowly, and it fades a little every day.

**Ads** run for 7 days and lift demand for a whole sector, rivals included. One campaign per sector.

| Ads | Cost | Demand | Reputation |
| --- | --- | --- | --- |
| Flyers | 1,500 g | +12% | +1 |
| Radio | 8,000 g | +22% | +2 |
| Television | 40,000 g | +35% | +4 |

**Markets.** Opening a bigger one is permanent and makes your lots push prices down less.

| Market | Depth | Cost | Reputation needed |
| --- | --- | --- | --- |
| Stardew Valley | x1 | free | 0 |
| Grampleton | x2 | 20,000 g | 10 |
| Zuzu City | x4 | 120,000 g | 25 |
| Ferngill Republic | x7 | 500,000 g | 40 |
| Overseas export | x12 | 2,000,000 g | 55 |

## Shares

Each firm has exactly 1,000 shares. A large buy drives the price up, a large sale drives it down, and the exchange takes 1%. The price follows the firm's profit.

On the 1st of each season a profitable firm pays dividends: your fraction of 40% of its profit, or of 70% if you control it. With more than half the shares you set its output: **Cut** (half), **As usual**, or **Expand** (40% more).

## Depot

Buy a lot cheap, sell it dear, or bring your own harvest and wait.

| Level | Slots | One-off price |
| --- | --- | --- |
| 1 | 150 | 4,000 g |
| 2 | 500 | 20,000 g |
| 3 | 1,500 | 80,000 g |
| 4 | 5,000 | 300,000 g |

- Buying costs 2% on top, selling 1% less. Reputation and skills don't help when you resell.
- Your own goods come back to your bag for free; bought ones cost a retail surcharge. Goods whose price depends on an ingredient (dried fruit, smoked fish and the like) can't be moved between depot and bag.
- Daily spoilage: cooked food 6%, fish 5%, animal products 3%, vegetables, fruit, flowers and forage 2%. The rest keeps. From level 3 an ice room halves it.
- Orders without a quality requirement can be filled straight from the depot.

## Workshops

| Workshop | Level 1 cost | Daily output at level 1 | Lines |
| --- | --- | --- | --- |
| Bakery | 6,000 g | 500 g | bread, cookies |
| Smelter | 9,000 g | 900 g | copper, iron, gold bars |
| Cannery | 11,000 g | 1,000 g | pickles, jelly |
| Creamery | 13,000 g | 1,200 g | cheese, goat cheese, mayonnaise, duck mayonnaise |
| Brewery | 16,000 g | 1,500 g | beer, pale ale, wine |
| Atelier | 20,000 g | 1,800 g | cloth, truffle oil |

- Levels 1 to 5 multiply output by 1, 2, 4, 7 and 12, and each level costs the base price times that number. A workshop can be at most one level above the number of bigger markets you have opened.
- "Daily output" is valued at normal prices. Wages are 20% of it; an idle crew gets half.
- Materials come from the depot first, the rest is bought. The products are sold or stored. Contracts hide much of the trade: the market feels 30% of what workshops buy and 50% of what they sell.
- Switches: pick the line, **Pause**, **Depot only**, **Store output**.

## Restaurant

| Level | Seats | Menu slots | Cost | Daily costs |
| --- | --- | --- | --- | --- |
| 1 | 8 | 3 | 30,000 g | 250 g |
| 2 | 20 | 5 | 80,000 g | 700 g |
| 3 | 45 | 7 | 220,000 g | 1,700 g |
| 4 | 90 | 9 | 600,000 g | 3,600 g |

The cook knows three home dishes; the rest come from your recipes. A plate sells for 1.95 times the dish's base price, adjusted by the market. Ingredients come from the depot first.

The rating (1 to 5) grows with a full and varied menu, pricey dishes and the **weekly taste** (hot soup, fish dishes, something sweet, vegetable dishes or something homemade), which also makes matching dishes 1.8 times as popular. A dish is fresh for two weeks, then loses 2.5% appeal a day, down to half; taking it off lets it recover. Popularity slowly follows the rating and fills the seats. Villagers leave reviews.

## Club

Prices here grow with your markets (x1, 1.6, 2.6, 4.5, 7). The figures below are the base ones.

### Startups

Three ideas are on offer, renewed weekly; three can run at once. A flop returns up to 15% of your stake, a so-so result 85 to 125%, a success about the multiplier.

| Venture | Stake | Days | Flop | Success | Success pays |
| --- | --- | --- | --- | --- | --- |
| A Game About Farming | 5,000 g | 14 | 35% | 30% | x3.4 |
| Hotel Under the Stars | 3,000 g | 10 | 20% | 30% | x2.2 |
| The Iron Dragon | 8,000 g | 12 | 40% | 25% | x3.8 |
| The Valley in One Hour | 6,000 g | 9 | 35% | 35% | x2.6 |
| Dream Wear | 7,000 g | 10 | 25% | 30% | x2.4 |
| The Giant Tomato | 9,000 g | 13 | 40% | 30% | x3.4 |
| Chest from the Deep | 10,000 g | 8 | 50% | 25% | x4.2 |
| The Great Novel | 4,000 g | 14 | 30% | 30% | x2.9 |

### Auction

Every Friday: three rare lots and three of five bidders (Morris, Mr. Qi, The Governor, The Veiled Lady, The Penniless Marquis). A bid adds 10%, a jump adds 40% and may scare them off. You pay only if you win.

### The man in a cloak

| Deal | Base price | What you get | Risk | Repeat after |
| --- | --- | --- | --- | --- |
| Tip-off | 800 g | news 2 or 3 days early, true 4 times in 5 | none | 1 day |
| Smear campaign | 4,000 g | a sector's demand drops for a week | 25%, -8 reputation | 7 days |
| Sabotage | 10,000 g | a firm's output falls, shares -12% | 35%, -14 reputation | 14 days |
| Anonymous tip | 3,000 g | if believed, the [tax inspector](taxes.md) visits a rival | 20%, -5 reputation | 14 days |

Dirty work also draws the tax office's attention, even when you aren't caught.

### Whims

| Whim | Base price | Repeat after |
| --- | --- | --- |
| Rain to order (tomorrow) | 2,500 g | 1 day |
| Fireworks | 3,000 g | 1 day |
| Mystery boxes | 5,000 g | 3 days |
| Feast for the valley (friendship with everyone you know) | 12,000 g | 28 days |

## Trade Yard

A real place behind the bus stop. The depot, workshops and restaurant stand there as buildings that grow with your business, and you can walk in. More in [the story](story.md#trade-yard).
