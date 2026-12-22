import { spawn } from 'node:child_process';
import { fileURLToPath } from 'node:url';
import { dirname, resolve } from 'node:path';
import { existsSync } from 'node:fs';

const suiteDir = dirname(fileURLToPath(import.meta.url));
const repoRoot = resolve(suiteDir, '../../..');

export default async function globalSetup() {
  const apiUrl = process.env.HELPDESK_E2E_API_URL || 'http://localhost:5158';
  const frontendUrl = process.env.HELPDESK_E2E_FRONTEND_URL || 'http://localhost:4200';
  const connection = process.env.HELPDESK_E2E_CONNECTION_STRING || '';
  const database = connection.split(';').map((part) => part.split('=').map((value) => value.trim()))
    .find(([key]) => ['database', 'initial catalog'].includes(key?.toLowerCase()))?.[1];

  if (database !== 'HelpDeskE2E') {
    throw new Error('E2E tests require HELPDESK_E2E_CONNECTION_STRING to target database HelpDeskE2E. Configure and start the API against that dedicated database first.');
  }
  const requiredCredentials = [
    'HELPDESK_TEST_PASSWORD', 'HELPDESK_EMPLOYEE_EMAIL', 'HELPDESK_SUPPORT_EMAIL',
    'HELPDESK_REPORTING_HEAD_EMAIL', 'HELPDESK_ADMIN_EMAIL'
  ];
  const missingCredentials = requiredCredentials.filter((key) => !process.env[key]);
  if (missingCredentials.length) throw new Error(`Missing E2E credentials: ${missingCredentials.join(', ')}.`);

  const processes = [];
  const shutdown = () => {
    for (const child of processes) if (child.exitCode === null) child.kill();
  };
  try {
    const api = new URL(apiUrl);
    const frontend = new URL(frontendUrl);
    const apiProjectDir = resolve(repoRoot, 'backend/src/HelpDesk.Api');
    const apiAssembly = resolve(process.env.HELPDESK_E2E_API_DLL || apiProjectDir + '/bin/Debug/net10.0/HelpDesk.Api.dll');
    if (!existsSync(apiAssembly)) throw new Error(`Built API assembly not found at ${apiAssembly}. Run 'dotnet build backend/HelpDesk.slnx' first.`);
    const apiChild = spawn('dotnet', [apiAssembly], {
      cwd: apiProjectDir,
      env: {
        ...process.env,
        ASPNETCORE_ENVIRONMENT: 'Development',
        ASPNETCORE_URLS: api.origin,
        ConnectionStrings__DefaultConnection: connection,
        Database__ApplyMigrationsOnStartup: 'true',
        Cors__AllowedOrigins__0: frontend.origin,
        RateLimiting__LoginPermitLimit: '100',
        RateLimiting__LoginWindowSeconds: '60',
        Logging__LogLevel__Microsoft: 'Warning',
        'Logging__LogLevel__Microsoft.EntityFrameworkCore.Database.Command': 'Warning'
      },
      stdio: 'inherit'
    });
    apiChild.on('error', (error) => { apiChild.spawnError = error; });
    processes.push(apiChild);

    const angularCli = resolve(repoRoot, 'frontend/node_modules/@angular/cli/bin/ng.js');
    const frontendChild = spawn(process.execPath, [angularCli, 'serve', '--host', frontend.hostname, '--port', frontend.port], {
      cwd: resolve(repoRoot, 'frontend'),
      env: process.env,
      stdio: 'inherit'
    });
    frontendChild.on('error', (error) => { frontendChild.spawnError = error; });
    processes.push(frontendChild);

    let response;
    await waitFor(`${api.origin}/api/health`, apiChild, 'HelpDesk API database health check', 120_000);
    response = await fetch(`${api.origin}/api/health`);
    if (!response.ok) throw new Error(`HelpDesk API health check returned HTTP ${response.status}.`);
    const health = await response.json();
    if (health?.data?.databaseStatus !== 'Connected') throw new Error('HelpDesk API health check reports a disconnected database.');
    await waitFor(frontend.origin, frontendChild, 'Angular frontend readiness check', 120_000);

    return async () => shutdown();
  } catch (error) {
    shutdown();
    throw error;
  }
}

async function waitFor(url, child, label, timeoutMs) {
  const deadline = Date.now() + timeoutMs;
  let lastError;
  while (Date.now() < deadline) {
    if (child.spawnError) throw new Error(`${label}: ${child.spawnError.message}`);
    if (child.exitCode !== null) throw new Error(`${label}: process exited with code ${child.exitCode}.`);
    try {
      const response = await fetch(url, { signal: AbortSignal.timeout(3000) });
      if (response.ok) return;
      lastError = new Error(`HTTP ${response.status}`);
    } catch (error) {
      lastError = error;
    }
    await new Promise((resolveDelay) => setTimeout(resolveDelay, 1000));
  }
  throw new Error(`${label} timed out at ${url}. ${lastError?.message || ''}`);
}
