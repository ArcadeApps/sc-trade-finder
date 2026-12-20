@echo off
if not "%~1"=="--market-v1" exit /b 1
echo {"terminals": [{"id": 1, "name": "Demo Mine", "star_system_name": "Stanton", "orbit_name": "ArcCorp"}, {"id": 2, "name": "Demo Port", "star_system_name": "Stanton", "orbit_name": "ArcCorp"}], "prices": [{"id_terminal": 1, "id_commodity": 7, "commodity_name": "Gold", "price_buy": 100, "scu_buy": 30}, {"id_terminal": 2, "id_commodity": 7, "commodity_name": "Gold", "price_sell": 150, "scu_sell": 20}]}
