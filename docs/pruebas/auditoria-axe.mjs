// Auditoría axe-core (WCAG 2.1 A y AA) de las pantallas clave, en 360 y 1280 px, modo claro y oscuro (RNF-07).
// Uso: en una carpeta fuera del repo, `npm i playwright-core@1 axe-core@4` y luego
//   node <ruta>/docs/pruebas/auditoria-axe.mjs <carpeta-salida>
// Requiere docker compose arriba (frontend en http://localhost:5173) y Google Chrome instalado.
import { readFileSync, writeFileSync } from 'node:fs';
import { createRequire } from 'node:module';
import { pathToFileURL } from 'node:url';
// Las dependencias se buscan en la carpeta desde donde se ejecuta (no se agregan al repo).
const require = createRequire(process.cwd() + '/');
const playwright = await import(pathToFileURL(require.resolve('playwright-core')).href);
const chromium = playwright.chromium ?? playwright.default.chromium;
const AXE = readFileSync(require.resolve('axe-core/axe.min.js'), 'utf8');
const salida = process.argv[2];
const B = 'http://localhost:5173';
const login = async e => (await (await fetch(B + '/api/auth/login', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ email: e, password: 'NexTalent2026!' }) })).json()).accessToken;

const PANTALLAS = [
  { rol: null, nombre: 'Inicio de sesión', ruta: '/' },
  { rol: null, nombre: 'Verificar correo (enlace inválido)', ruta: '/verificar-correo?token=x' },
  { rol: 'candidato1@nextalent.mx', nombre: 'Buscar vacantes', nav: null },
  { rol: 'candidato1@nextalent.mx', nombre: 'Detalle de vacante', accion: async p => { await p.locator('[role=button][aria-pressed]').first().click(); await p.getByRole('dialog').first().waitFor({ timeout: 8000 }).catch(() => {}); } },
  { rol: 'candidato1@nextalent.mx', nombre: 'Mis postulaciones', nav: /postulaciones/i },
  { rol: 'candidato1@nextalent.mx', nombre: 'Mi cuenta (candidato)', nav: /cuenta/i },
  { rol: 'reclutador1@empresa1.mx', nombre: 'Tablero Kanban', nav: null },
  { rol: 'reclutador1@empresa1.mx', nombre: 'Publicar vacante', nav: /publicar/i },
  { rol: 'reclutador1@empresa1.mx', nombre: 'Notificaciones', nav: /notificaciones|avisos/i },
  { rol: 'reclutador1@empresa1.mx', nombre: 'Mi cuenta (reclutador)', nav: /cuenta/i },
  { rol: 'admin@nextalent.mx', nombre: 'Empresas por verificar', nav: null },
  { rol: 'admin@nextalent.mx', nombre: 'Habilidades propuestas', nav: /habilidades/i },
  { rol: 'admin@nextalent.mx', nombre: 'Vacantes reportadas', nav: /report/i },
];
const tokens = {};
for (const p of PANTALLAS) if (p.rol && !tokens[p.rol]) tokens[p.rol] = await login(p.rol);

const nav = await chromium.launch({ executablePath: 'C:/Program Files/Google/Chrome/Application/chrome.exe' });
const resultados = [];
for (const ancho of [360, 1280]) for (const oscuro of [false, true]) for (const pant of PANTALLAS) {
  const ctx = await nav.newContext({ viewport: { width: ancho, height: 900 } });
  await ctx.addInitScript(([t, o]) => { if (t) sessionStorage.setItem('nextalent-token', JSON.stringify({ token: t, correo: 'x' })); localStorage.setItem('nextalent-dark', String(o)); }, [pant.rol ? tokens[pant.rol] : null, oscuro]);
  const p = await ctx.newPage();
  await p.goto(B + (pant.ruta ?? '/'), { waitUntil: 'networkidle' });
  if (pant.nav) {
    // En móvil la navegación es la barra inferior con etiqueta corta; por eso se busca con una expresión.
    const boton = p.getByRole('navigation').getByRole('button', { name: pant.nav }).first();
    await boton.click();
    await p.waitForLoadState('networkidle');
  }
  if (pant.accion) await pant.accion(p);
  await p.waitForTimeout(600);
  await p.addScriptTag({ content: AXE });
  const r = await p.evaluate(async () => await window.axe.run(document, { runOnly: { type: 'tag', values: ['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa'] }, resultTypes: ['violations'] }));
  const viol = r.violations.map(v => ({ id: v.id, impacto: v.impact, ayuda: v.help, nodos: v.nodes.length, ejemplo: v.nodes[0]?.target?.join(' ') }));
  resultados.push({ pantalla: pant.nombre, ancho, modo: oscuro ? 'oscuro' : 'claro', violaciones: viol });
  const resumen = viol.map(v => `${v.impacto}:${v.id}(${v.nodos})`).join(' ') || 'sin violaciones';
  console.log(`${ancho}px ${oscuro ? 'oscuro' : 'claro '} | ${pant.nombre}: ${resumen}`);
  await ctx.close();
}
await nav.close();
writeFileSync(`${salida}/axe.json`, JSON.stringify(resultados, null, 2));
