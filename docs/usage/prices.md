# Market prices

[← Usage guide](README.md)

## Market sources

UEX is the default provider and needs no API key. It supplies [terminals](https://uexcorp.space/api/documentation/id/get_terminals/) and prices through [commodities_prices_all](https://uexcorp.space/api/documentation/id/get_commodities_prices_all/).

Select providers in **Settings → Plugins**. To edit a provider, click **Configure…**, fill in the fields and click **Done**. Your edits stay in draft until you click **Save settings**. The app saves regular fields locally. It masks secrets and keeps them in memory until you quit.

### Using sc-trade.tools

Enter your API token under **Settings → Plugins → sc-trade.tools → Configure…** each time you start the app.

The planner reads every page of [commodity transactions](https://sc-trade.tools/swagger-ui/index.html#/Commodity%20%2F%20Item/getTransactions_1) and converts shop transactions to the prices you pay or receive per SCU. It estimates demand from the shop's free inventory space.

The transactions have no report timestamps. Prices show an unknown age, and your local corrections stay in effect until you remove them.

### Refreshing and comparing prices

Providers refresh independently at startup, after provider changes, every 30 minutes and when you click **Refresh**. If a refresh fails, the planner keeps that provider's cached prices.

The sync age reflects the oldest market in use. Hover over the provider count to see when each one last synced.

The planner ranks routes across providers and labels each result with its source. Both prices and availability come from one provider per route.

The manual picker combines terminals only when their system, orbit, moon and terminal names match exactly and identify one terminal per provider.

## Review prices

Once a market loads, open **Import screenshot** to correct a price on your device. If you've loaded several markets, choose which provider to correct. Click **+ Add price** to enter a price without Tesseract.

### Scan a screenshot

Install Tesseract 5 and its English language data. On Windows, the app looks for `%ProgramFiles%\Tesseract-OCR\tesseract.exe` first, then tries `tesseract.exe` on `PATH`.

Click **Choose screenshot…** and select a PNG, JPEG, BMP or WebP file up to 20 MB. Tesseract runs locally. The app never uploads or saves your screenshot.

Choose **Full terminal** if the image shows your inventory on the left and the station on the right. The scanner splits the image down the middle. For a crop, choose **Station panel only** or **Player inventory only**.

Choose **BUY** or **SELL** from your perspective. Inventory rows default to selling. Changing the panel or tab rebuilds the rows from the scan, so set both before you edit.

### Check and apply prices

1. Check the terminal and the local time you saw the prices. Both apply to every selected row.
2. Check each commodity, trade direction and price per SCU. Tesseract can mistake your balance or a quantity for a price. The app leaves unavailable or ambiguous rows unchecked.
3. Select the rows you want to keep, tick the review box and click **Apply selected prices**.

A correction replaces your last report for that provider, terminal, commodity and direction. Your price applies only while your report is newer than the provider's. Corrections never change stock or demand. Both start as unknown for a new terminal and commodity pair.

Open **Price overrides** to review or remove saved reports.
