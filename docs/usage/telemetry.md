# Star Citizen telemetry

[← Usage guide](README.md)

1. In Star Citizen 5.0, open **Options → Comms, FOIP, VR & Head Tracking**. Set **Game Telemetry** to **Yes** and **Local Services Access** to **Local Only**. You can leave actions and debug information off.
2. In Trade Finder, open **Settings → Telemetry**. Click **Browse** and choose the `StarCitizen` folder that contains `LIVE`, `PTU` or other game environments. On Linux, select the same folder in your Proton installation. A typed in-game passphrase overrides automatic detection until you quit.
3. Save your settings. Look for your location and balance in the status bar. Hover over it to see the location hierarchy, record ID and flight details.

Trade Finder converts previously saved `attributes.xml` and `Game.log` paths to the base folder automatically. Each time it connects, it checks each environment for `user/client/0/Profiles/default/attributes.xml`. If several profiles exist, the newest `Game.log` timestamp indicates which environment to use. If logs are missing or tied, the newest profile wins.

The **Location & flight** overlay shows your ship, fuel levels, quantum destination and ETA when the game supplies them.

With **Use my live balance as the trade budget** on, the planner uses your full balance, even when it's zero. If the balance is unavailable, the planner uses your saved manual budget. Telemetry doesn't include cargo capacity, stock or commodity prices.

## Ship capacity

In either mode, sit in the pilot seat to identify your ship. Trade Finder looks up the ship class in its built-in catalog and fills in **Cargo**. For modular ships, **Select installed module** sets the total capacity and saves your choice for that ship class. Until you choose a module, the planner uses the stock configuration. Check this choice when you change modules or fly another ship of the same class.

The game doesn't report how much cargo is aboard. For a partial load, edit **Cargo** to the space you have left. Click **Use … SCU** to restore the full capacity. **Last ship** keeps your selection and any temporary edit while you walk to a terminal. Switching ship classes clears the edit. An unknown ship, loading screen or disconnect restores your saved manual capacity.

## How the planner finds you

The planner uses the most specific location the game shows. It looks up [English location names](https://github.com/Dymerz/StarCitizen-Localization/blob/main/data/Localization/english/global.ini) for known record IDs and uses the game's display name for the rest.

A missing location, loading screen or disconnect clears automatic matches. **Simple** mode waits for a new location. To pick a terminal manually, switch to **Advanced** and turn off **Follow telemetry**. The app retries dropped connections and rereads your profile on reconnect. If the game rejects the passphrase, enter a new one in settings or wait for the game to update your profile.

The app reads the [Game Telemetry API](https://developers.robertsspaceindustries.com/sc/sdk/5.0.0/telemetry/) over local gRPC at `127.0.0.1:2942`. It sends no game actions. It saves the base folder, budget preference and your module choices. The passphrase and live data stay in memory. Clear both connection fields to disconnect.
