import { spawn } from "node:child_process";
import { createRequire } from "node:module";
const require = createRequire(import.meta.url);
const environment = { ...process.env };
// Editors based on Electron can export this to their integrated terminals.
delete environment.ELECTRON_RUN_AS_NODE;
const args = process.argv.slice(2);
// Ozone must be selected before Electron starts, not in app.whenReady().
if (
  process.platform === "linux" &&
  environment.DISPLAY &&
  !args.some((argument) => /^--ozone-platform(?:=|$)/.test(argument))
) {
  args.unshift("--ozone-platform=x11");
}
const child = spawn(require("electron"), [".", ...args], {
  stdio: "inherit",
  env: environment,
});
child.on("error", (error) => {
  console.error(error.message);
  process.exitCode = 1;
});
child.on("exit", (code) => {
  process.exitCode = code ?? 1;
});
