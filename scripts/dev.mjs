// Runs the ASP.NET Core API (with hot reload) and the Vite dev server together.
// Ctrl+C stops both.
import { spawn } from 'node:child_process';

const processes = [
  spawn('dotnet', ['watch', '--project', 'api', 'run'], { stdio: 'inherit', shell: true }),
  spawn('npm', ['run', 'dev', '--prefix', 'web'], { stdio: 'inherit', shell: true }),
];

const stopAll = () => processes.forEach((p) => p.kill());
process.on('SIGINT', stopAll);
process.on('SIGTERM', stopAll);
processes.forEach((p) => p.on('exit', (code) => {
  if (code) {
    stopAll();
    process.exit(code);
  }
}));
