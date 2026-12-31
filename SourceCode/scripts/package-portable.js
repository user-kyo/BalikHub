import fs from 'fs';
import path from 'path';
import { execSync } from 'child_process';
import { fileURLToPath } from 'url';

const __filename = fileURLToPath(import.meta.url);
const __dirname = path.dirname(__filename);
const sourceDir = path.resolve(__dirname, '..'); // SourceCode/
const repoRoot = path.resolve(sourceDir, '..');   // lost-found/
const appDir = path.resolve(repoRoot, 'BalikHub-App');

console.log('====================================================');
console.log('   BalikHub App Builder (Standalone Executable)     ');
console.log('   Output: BalikHub-App/                            ');
console.log('====================================================\n');

// 1. Build Frontend
console.log('1️⃣  Building React/Vite frontend...');
execSync('npm run build', { cwd: sourceDir, stdio: 'inherit' });

// 2. Bundle Backend with esbuild
console.log('\n2️⃣  Bundling Node.js backend server with esbuild...');
const esbuildCmd = `node "${path.join(sourceDir, 'node_modules', 'esbuild', 'bin', 'esbuild')}" backend/server.ts --bundle --platform=node --format=cjs --external:@prisma/client --external:.prisma/client --external:bcrypt --external:vite --sourcemap --outfile=dist/server_bundled.cjs`;
execSync(esbuildCmd, { cwd: sourceDir, stdio: 'inherit' });

// 3. Prepare BalikHub-App Target Directory
console.log('\n3️⃣  Cleaning and preparing BalikHub-App directory...');
if (fs.existsSync(appDir)) {
  fs.rmSync(appDir, { recursive: true, force: true });
}
fs.mkdirSync(appDir, { recursive: true });
fs.mkdirSync(path.join(appDir, 'app', 'public'), { recursive: true });
fs.mkdirSync(path.join(appDir, 'app', 'data'), { recursive: true });
fs.mkdirSync(path.join(appDir, 'app', 'node_modules'), { recursive: true });
fs.mkdirSync(path.join(appDir, 'database'), { recursive: true });
fs.mkdirSync(path.join(appDir, 'runtime'), { recursive: true });

// Helper to copy recursively
function copyRecursive(src, dest, filterFn = null) {
  if (!fs.existsSync(src)) return;
  const stat = fs.statSync(src);
  if (stat.isDirectory()) {
    if (filterFn && !filterFn(src, true)) return;
    if (!fs.existsSync(dest)) fs.mkdirSync(dest, { recursive: true });
    for (const child of fs.readdirSync(src)) {
      copyRecursive(path.join(src, child), path.join(dest, child), filterFn);
    }
  } else {
    if (filterFn && !filterFn(src, false)) return;
    fs.copyFileSync(src, dest);
  }
}

// 4. Populate app/ directory
console.log('4️⃣  Copying application server and static assets...');
fs.copyFileSync(
  path.join(sourceDir, 'dist', 'server_bundled.cjs'),
  path.join(appDir, 'app', 'server.cjs')
);

copyRecursive(path.join(sourceDir, 'dist', 'index.html'), path.join(appDir, 'app', 'public', 'index.html'));
copyRecursive(path.join(sourceDir, 'dist', 'assets'), path.join(appDir, 'app', 'public', 'assets'));

const lexiconSrc = path.join(sourceDir, 'backend', 'data', 'lexicon_fil_en.csv');
if (fs.existsSync(lexiconSrc)) {
  fs.copyFileSync(lexiconSrc, path.join(appDir, 'app', 'data', 'lexicon_fil_en.csv'));
}
const tfidfSrc = path.join(sourceDir, 'backend', 'data', 'tfidf_model.joblib');
if (fs.existsSync(tfidfSrc)) {
  fs.copyFileSync(tfidfSrc, path.join(appDir, 'app', 'data', 'tfidf_model.joblib'));
}

// Copy SQLite Database
console.log('5️⃣  Copying SQLite database into database/dev.db...');
const dbSrc = path.join(sourceDir, 'backend', 'prisma', 'dev.db');
if (fs.existsSync(dbSrc)) {
  fs.copyFileSync(dbSrc, path.join(appDir, 'database', 'dev.db'));
}

// Copy native modules
console.log('6️⃣  Copying native runtime dependencies (@prisma, bcrypt)...');
const modulesToCopy = ['@prisma', '.prisma', 'bcrypt', 'node-addon-api', 'node-gyp-build'];
for (const mod of modulesToCopy) {
  const modSrc = path.join(sourceDir, 'node_modules', mod);
  const modDest = path.join(appDir, 'app', 'node_modules', mod);
  if (fs.existsSync(modSrc)) {
    copyRecursive(modSrc, modDest);
  }
}

// Copy node.exe into runtime/
console.log('7️⃣  Bundling portable Node.js runtime into runtime/...');
let systemNodePath = 'C:\\Program Files\\nodejs\\node.exe';
try {
  const whereNode = execSync('where.exe node', { encoding: 'utf-8' }).split(/\r?\n/)[0].trim();
  if (whereNode && fs.existsSync(whereNode)) {
    systemNodePath = whereNode;
  }
} catch (e) {
  // Use fallback
}

if (fs.existsSync(systemNodePath)) {
  fs.copyFileSync(systemNodePath, path.join(appDir, 'runtime', 'node.exe'));
}

// Compile BalikHub.exe inside BalikHub-App/
console.log('8️⃣  Compiling native Windows launcher (BalikHub-App/BalikHub.exe)...');
const cscPaths = [
  'C:\\Windows\\Microsoft.NET\\Framework64\\v4.0.30319\\csc.exe',
  'C:\\Windows\\Microsoft.NET\\Framework\\v4.0.30319\\csc.exe'
];
const cscExe = cscPaths.find(p => fs.existsSync(p));
if (cscExe) {
  const launcherCs = path.join(__dirname, 'Launcher.cs');
  const targetExe = path.join(appDir, 'BalikHub.exe');
  const compileCmd = `"${cscExe}" /target:winexe /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /out:"${targetExe}" "${launcherCs}"`;
  execSync(compileCmd, { stdio: 'inherit' });
  console.log('   ✅ BalikHub.exe compiled successfully!');
}

// Create Start-BalikHub.bat inside BalikHub-App/
const batContent = `@echo off
title BalikHub Console Launcher
cd /d "%~dp0app"
set NODE_ENV=production
set PORT=3000
set DATABASE_URL=file:%~dp0database\\dev.db
echo ====================================================
echo   BalikHub Guidance Office - Portable Console
echo   Starting local server at http://localhost:3000
echo ====================================================
start "" http://localhost:3000
..\\runtime\\node.exe server.cjs
pause
`;
fs.writeFileSync(path.join(appDir, 'Start-BalikHub.bat'), batContent);

// User README in BalikHub-App
const appReadme = `================================================================================
  BALIKHUB APP (PORTABLE FLASH DRIVE EDITION)
  School Guidance Office Lost & Found System — San Pablo City / Laguna College
================================================================================

HOW TO USE ON ANY COMPUTER:
--------------------------------------------------------------------------------
1. Copy this "BalikHub-App" folder onto your USB Flash Drive.
2. Plug the USB Flash Drive into any computer (at school, defense, or home).
3. Open the folder and double-click "BalikHub.exe".
4. The system starts automatically and pops open Google Chrome or Microsoft Edge
   straight to the BalikHub homepage (http://localhost:3000)!
5. All items, claims, and audit logs you create are saved directly to the USB drive
   inside "database\\dev.db".
6. When done, simply click "Stop & Exit" or close the launcher window.

NO PREREQUISITES REQUIRED:
- No Node.js required
- No Python required
- No Git or npm required
- No installation or Admin rights needed
================================================================================
`;
fs.writeFileSync(path.join(appDir, 'README.txt'), appReadme);

console.log('\n====================================================');
console.log('🎉 BalikHub-App Package Created Successfully!');
console.log(`📁 Location: ${appDir}`);
console.log('   Executable: BalikHub-App/BalikHub.exe');
console.log('====================================================\n');
