import { useCallback, useEffect, useState } from "react";
import { fetchMarket } from "./api";
import { readStored, saveStored } from "../../shared/lib/storage";
import type { Market } from "../trading/trading";

export function useMarket() {
  const [state, setState] = useState(() => ({
    market: readStored<Market | null>("market", null),
    loading: false,
    error: "",
    notice: "",
  }));
  const setNotice = useCallback((notice: string) => {
    setState((current) => ({ ...current, notice }));
  }, []);
  const refresh = useCallback(async () => {
    setState((current) => ({ ...current, loading: true, error: "" }));
    try {
      const market = await fetchMarket();
      const cached = saveStored("market", market);
      setState((current) => ({
        ...current,
        market,
        loading: false,
        notice: cached
          ? current.notice
          : "Market loaded, but local storage is full. It could not be cached.",
      }));
    } catch (error) {
      setState((current) => ({
        ...current,
        loading: false,
        error: error instanceof Error ? error.message : "Could not reach UEX",
      }));
    }
  }, []);
  useEffect(() => {
    void refresh();
    const id = setInterval(() => void refresh(), 30 * 60 * 1000);
    return () => clearInterval(id);
  }, [refresh]);
  return { ...state, refresh, setNotice };
}
