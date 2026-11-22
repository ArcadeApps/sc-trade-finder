import { createRoot } from "react-dom/client";
import { App } from "./app/App";
import { OverlayView } from "./features/overlay/Overlay";
import "./app/styles.css";

createRoot(document.getElementById("root")!).render(
  new URLSearchParams(window.location.search).has("overlay") ? (
    <OverlayView />
  ) : (
    <App />
  ),
);
