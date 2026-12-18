#!/usr/bin/env node
// Creates your private local settings in one go (nothing here is committed to git):
//   src/Services/<Service>/appsettings.Local.json   (SQL Server connection string; admin account for Identity)
//   web/.env.local                                    (web app -> gateway address)
// Run from the repo root:   node scripts/setup-local.mjs        (add --force to overwrite existing files)
import fs from "node:fs";
import path from "node:path";
import readline from "node:readline/promises";
import { stdin as input, stdout as output } from "node:process";

const force = process.argv.includes("--force");
const services = [
  { name: "Identity", key: "IdentitySqlServer" },
  { name: "Core", key: "CoreSqlServer" },
  { name: "Billing", key: "BillingSqlServer" },
  { name: "Ai", key: "AiSqlServer" },
  { name: "Notifications", key: "NotificationsSqlServer" },
];

const rl = readline.createInterface({ input, terminal: Boolean(input.isTTY) });
const lines = rl[Symbol.asyncIterator]();
const ask = async (q, def = "") => {
  output.write(def ? `${q} [${def}]: ` : `${q}: `);
  const next = await lines.next();
  if (!input.isTTY) output.write("\n");
  return ((next.done ? "" : next.value).trim() || def);
};

// Quote a connection-string value if it contains characters that would break the string.
const quote = (v) => (/[;'"=]/.test(v) ? `'${v.replace(/'/g, "''")}'` : v);

console.log("\nConsultHub local setup\n----------------------");
console.log("This writes git-ignored files with your SQL Server login. Press Enter to accept a default.\n");

const server = await ask("SQL Server address (for example localhost\\SQLEXPRESS or 10.0.0.5)");
if (!server) { console.error("A server address is required."); process.exit(1); }
const database = await ask("Database name (create it first, see docs/RUN_GUIDE.md step 3)", "Consult_Hub");
const windowsAuth = (await ask("Use Windows authentication instead of a SQL login? (y/N)", "N")).toLowerCase().startsWith("y");

let credentials = "Trusted_Connection=True";
if (!windowsAuth) {
  const user = await ask("SQL login name");
  const password = await ask("SQL login password (shown while you type; this file stays on your machine)");
  credentials = `User ID=${quote(user)};Password=${quote(password)}`;
}
const connection = `Server=${server};Database=${database};${credentials};TrustServerCertificate=True;MultipleActiveResultSets=True;Encrypt=True`;

const adminEmail = await ask("Admin account email for the first sign-in", "admin@example.com");
let adminPassword = "";
for (;;) {
  adminPassword = await ask("Admin password (10+ characters, with letters and numbers)", "ChangeMe12345");
  if (adminPassword.length >= 10 && /[A-Za-z]/.test(adminPassword) && /\d/.test(adminPassword)) break;
  console.log("  Too weak: use at least 10 characters including a letter and a number.");
}
rl.close();

let written = 0, skipped = 0;
function write(file, content) {
  if (fs.existsSync(file) && !force) { console.log(`  skipped (already exists): ${file}`); skipped++; return; }
  fs.writeFileSync(file, content, "utf8");
  console.log(`  wrote: ${file}`);
  written++;
}

console.log("");
for (const svc of services) {
  const dir = path.join("src", "Services", svc.name, `ConsultHub.${svc.name}`);
  const examplePath = path.join(dir, "appsettings.Local.json.example");
  if (!fs.existsSync(examplePath)) { console.error(`Missing ${examplePath}. Run this from the repository root.`); process.exit(1); }
  const json = JSON.parse(fs.readFileSync(examplePath, "utf8"));
  json.ConnectionStrings[svc.key] = connection;
  if (svc.name === "Identity") { json.Seed.AdminEmail = adminEmail; json.Seed.AdminPassword = adminPassword; }
  write(path.join(dir, "appsettings.Local.json"), JSON.stringify(json, null, 2) + "\n");
}

const envExample = path.join("web", ".env.local.example");
if (fs.existsSync(envExample)) write(path.join("web", ".env.local"), fs.readFileSync(envExample, "utf8"));

console.log(`\nDone: ${written} file(s) written, ${skipped} skipped.`);
console.log("Next: dotnet build ConsultHub.sln   then follow docs/RUN_GUIDE.md from step 5.\n");
