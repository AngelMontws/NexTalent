// Lighthouse móvil (configuración por defecto: Moto G Power, 4G lenta simulada y CPU 4x más lenta)
// sobre la compilación de producción servida por nginx (docker compose, puerto 5173).
// Cada pantalla se mide 3 veces con caché vacía y se reporta la corrida mediana (por puntaje de rendimiento).
// Uso: en una carpeta fuera del repo, `npm i puppeteer-core lighthouse@12` y luego
//   node <ruta>/docs/pruebas/auditoria-lighthouse.mjs <carpeta-salida>
// Requiere docker compose arriba (frontend en http://localhost:5173) y Google Chrome instalado.
import { writeFileSync } from 'node:fs';
import { createRequire } from 'node:module';
import { pathToFileURL } from 'node:url';
// Las dependencias se buscan en la carpeta desde donde se ejecuta (no se agregan al repo).
const requerir = createRequire(process.cwd() + '/');
const cargar = async nombre => import(pathToFileURL(requerir.resolve(nombre)).href);
const puppeteer = (await cargar('puppeteer-core')).default;
const { startFlow } = await cargar('lighthouse');
const salida = process.argv[2];
const B = 'http://localhost:5173';
const CORRIDAS = 3;
const login = async e => (await (await fetch(B + '/api/auth/login', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ email: e, password: 'NexTalent2026!' }) })).json()).accessToken;

const casos = [
  { nombre: 'Inicio de sesión', correo: null },
  { nombre: 'Candidato: Buscar vacantes', correo: 'candidato1@nextalent.mx' },
  { nombre: 'Reclutador: Tablero Kanban', correo: 'reclutador1@empresa1.mx' },
  { nombre: 'Administrador: Empresas por verificar', correo: 'admin@nextalent.mx' },
];
const navegador = await puppeteer.launch({ executablePath: 'C:/Program Files/Google/Chrome/Application/chrome.exe', headless: true });
const filas = [];
for (const caso of casos) {
  const corridas = [];
  for (let i = 0; i < CORRIDAS; i++) {
    const token = caso.correo ? await login(caso.correo) : null;
    // Contexto nuevo por corrida: caché vacía, como la primera visita desde un celular.
    const contexto = await navegador.createBrowserContext();
    const pagina = await contexto.newPage();
    if (token) await pagina.evaluateOnNewDocument(t => sessionStorage.setItem('nextalent-token', JSON.stringify({ token: t, correo: 'x' })), token);
    const flujo = await startFlow(pagina, { name: caso.nombre, config: { extends: 'lighthouse:default', settings: { disableStorageReset: Boolean(token), onlyCategories: ['performance', 'accessibility', 'best-practices', 'seo'] } } });
    await flujo.navigate(B + '/');
    const [paso] = (await flujo.createFlowResult()).steps;
    corridas.push({ lhr: paso.lhr, reporte: await flujo.generateReport() });
    await contexto.close();
  }
  corridas.sort((a, b) => a.lhr.categories.performance.score - b.lhr.categories.performance.score);
  const { lhr, reporte } = corridas[Math.floor(CORRIDAS / 2)];
  const c = lhr.categories, a = lhr.audits;
  const fila = {
    pantalla: caso.nombre,
    corridas: corridas.map(x => Math.round(x.lhr.categories.performance.score * 100)),
    rendimiento: Math.round(c.performance.score * 100), accesibilidad: Math.round(c.accessibility.score * 100),
    buenasPracticas: Math.round(c['best-practices'].score * 100), seo: Math.round(c.seo.score * 100),
    FCP: a['first-contentful-paint'].displayValue, LCP: a['largest-contentful-paint'].displayValue,
    TBT: a['total-blocking-time'].displayValue, CLS: a['cumulative-layout-shift'].displayValue,
    accesibilidadPendiente: Object.values(a).filter(x => lhr.categories.accessibility.auditRefs.some(r => r.id === x.id) && x.score === 0).map(x => x.id),
  };
  filas.push(fila);
  writeFileSync(`${salida}/lighthouse-${filas.length}.html`, reporte);
  console.log(JSON.stringify(fila));
}
await navegador.close();
writeFileSync(`${salida}/lighthouse.json`, JSON.stringify(filas, null, 2));
