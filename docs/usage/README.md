# Using SC Trade Finder

[Installation](../../README.md#install) · [Telemetry](telemetry.md) · [Market prices](prices.md) · [Overlay](overlay.md) · [Settings and data](settings.md)

## Find a trade

The planner uses UEX by default. You can plan a route without an API key or a running game.

1. Choose where to start.
   - **Advanced** lets you plan manually. Turn off **Follow telemetry** and choose a star system, orbit and buy terminal.
   - **Simple** uses your live location. Click **Set up telemetry** and follow the [connection instructions](telemetry.md). The planner checks all buy terminals at your location and finds buyers in the same system.
2. Enter your available cargo space in SCU and your budget in aUEC. If the planner detects a modular ship, [select the installed module](telemetry.md#ship-capacity).
3. Pick one of the top 30 routes to see costs, revenue, profit, ROI and the age of each price report. The [overlay](overlay.md) follows your selection.

## Choose where to buy and sell

In **Advanced** mode, look under the parent planet for Lagrange points. You can set a minimum ROI and clear **Same system only** to include other systems.

Turn on **Follow telemetry** to choose among terminals that match your live location. The planner remembers your manual selections separately.

Already have a destination? Turn on **Between two terminals** and pick both stops, even if they're in different systems. **Compare both directions** ranks outbound and return trades together by total profit. Turn off **Between two terminals** to search all destinations with your previous **Same system only** setting.

## How the planner calculates profit

In the [demo market](../plugins.md#write-a-script-plugin), Demo Mine offers 30 SCU of Gold at 100 aUEC per SCU. Demo Port pays 150 aUEC per SCU but only wants 20 SCU. Even with room and money for all 30, you'd buy 20 and earn 1,000 aUEC.

```text
quantity = floor(min(cargo SCU, budget / buy price, reported supply, reported demand))
profit = quantity × (sell price − buy price)
ROI = 100 × (sell price − buy price) / buy price
```

Zero supply or demand rules out a trade. If a quantity is missing or negative, the planner marks it as unknown and skips that limit. Check stock and prices on your server before you load up.

Profit excludes fuel and fees. The planner also ignores travel time, risk, legality and how containers fit in your hold.
