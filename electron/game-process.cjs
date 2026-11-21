const fs = require("node:fs/promises");
const path = require("node:path");

function isGameExecutable(value) {
  return value.split(/[\\/]/).pop().toLowerCase() === "starcitizen.exe";
}

// Wine/Proton exposes the Windows executable as the process name or argv[0].
// Inspect only argv[0]: launchers can mention the game in their arguments.
async function isStarCitizenRunning(procRoot = "/proc") {
  const entries = await fs.readdir(procRoot);
  const matches = await Promise.all(
    entries
      .filter((entry) => /^\d+$/.test(entry))
      .map(async (pid) => {
        try {
          const directory = path.join(procRoot, pid);
          const name = await fs.readFile(path.join(directory, "comm"), "utf8");
          if (isGameExecutable(name.trim())) return true;
          const command = await fs.readFile(
            path.join(directory, "cmdline"),
            "utf8",
          );
          return isGameExecutable(command.split("\0")[0]);
        } catch (error) {
          // Processes can exit during a scan; other users' processes may be hidden.
          if (["ENOENT", "ESRCH", "EACCES", "EPERM"].includes(error.code))
            return false;
          throw error;
        }
      }),
  );
  return matches.some(Boolean);
}

module.exports = { isStarCitizenRunning };
