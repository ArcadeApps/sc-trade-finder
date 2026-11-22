import { test } from "node:test";
import assert from "node:assert/strict";
import { createRequire } from "node:module";
import { mkdtemp, mkdir, writeFile, rm } from "node:fs/promises";
import { tmpdir } from "node:os";
import path from "node:path";
const { isStarCitizenRunning } = createRequire(import.meta.url)(
  "../electron/game-log/process.cjs",
);

test("detects the game process under Wine without matching launcher arguments", async () => {
  const directory = await mkdtemp(path.join(tmpdir(), "sc-process-test-"));
  async function processEntry(pid: string, name: string, command: string) {
    await mkdir(path.join(directory, pid), { recursive: true });
    await writeFile(path.join(directory, pid, "comm"), name + "\n");
    await writeFile(path.join(directory, pid, "cmdline"), command);
  }
  try {
    await processEntry(
      "10",
      "RSI Launcher",
      "launcher\0C:\\Games\\StarCitizen.exe\0",
    );
    await processEntry("11", "other.exe", "OtherStarCitizen.exe\0");
    await mkdir(path.join(directory, "12")); // Process exited during the scan.
    assert.equal(await isStarCitizenRunning(directory), false);
    await processEntry("20", "StarCitizen.exe", "wine64\0");
    assert.equal(await isStarCitizenRunning(directory), true);
    await rm(path.join(directory, "20"), { recursive: true });
    await processEntry(
      "21",
      "wine64",
      "C:\\Games\\StarCitizen\\LIVE\\StarCitizen.exe\0",
    );
    assert.equal(await isStarCitizenRunning(directory), true);
    await processEntry("21", "wine64", "/games/LIVE/starcitizen.exe\0");
    assert.equal(await isStarCitizenRunning(directory), true);
  } finally {
    await rm(directory, { recursive: true, force: true });
  }
});
