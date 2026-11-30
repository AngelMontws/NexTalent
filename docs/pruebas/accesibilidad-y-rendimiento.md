# RNF-07 y RNF-08: accesibilidad (axe) y rendimiento móvil (Lighthouse)

**Fecha:** 29/11/2026 · **Entorno:** `docker compose` local, compilación de producción servida por nginx (`http://localhost:5173`) · **Responsable:** Frontend
**Requisitos:**
- **RNF-07:** contraste de 4.5:1 como mínimo, WCAG 2.1 AA y 0 errores críticos en axe DevTools.
- **RNF-08 y entregable de Frontend (§4.2):** Lighthouse de 90 o más en móvil.

**Resultado: APROBADA.**
- **axe:** 0 fallos de WCAG 2.1 A/AA en 52 revisiones (13 pantallas × 2 anchos × 2 modos).
- **Lighthouse móvil:** rendimiento de 91 a 99 y accesibilidad de 100 en las 4 pantallas de entrada.

## Lighthouse móvil

Configuración por defecto de Lighthouse 12: Moto G Power, 4G lenta simulada y CPU 4 veces más lenta. Cada pantalla se midió 3 veces con la caché vacía; la tabla muestra la corrida mediana.

| Pantalla | Rendimiento (3 corridas) | Accesibilidad | Buenas prácticas | SEO | FCP | LCP | TBT | CLS |
|---|---|---|---|---|---|---|---|---|
| Inicio de sesión | **99** (98, 99, 99) | 100 | 100 | 100 | 1.4 s | 2.1 s | 30 ms | 0 |
| Candidato: Buscar vacantes | **91** (90, 91, 91) | 100 | 100 | 100 | 1.7 s | 3.0 s | 120 ms | 0.073 |
| Reclutador: Tablero Kanban | **92** (91, 92, 93) | 100 | 100 | 100 | 1.6 s | 3.1 s | 70 ms | 0.042 |
| Administrador: Empresas por verificar | **98** (98, 98, 98) | 100 | 100 | 100 | 1.6 s | 2.1 s | 20 ms | 0.033 |

Datos completos: `auditoria-lighthouse-2026-11-29.json`.

## axe-core (WCAG 2.1 A y AA)

Se revisaron estas pantallas en 360 px y en 1280 px, en modo claro y en modo oscuro:

| Rol | Pantallas |
|---|---|
| Sin sesión | Inicio de sesión, verificar correo |
| Candidato | Buscar vacantes, detalle de vacante, Mis postulaciones, Mi cuenta |
| Reclutador | Tablero Kanban, publicar vacante, notificaciones, Mi cuenta |
| Administrador | Empresas por verificar, habilidades propuestas, vacantes reportadas |

Las 52 revisiones salieron sin violaciones. Datos completos: `auditoria-axe-2026-11-29.json`.

## Qué se corrigió para llegar ahí

| Hallazgo inicial | Corrección |
|---|---|
| **Contraste insuficiente** (axe «serious» en todas las pantallas; hasta 57 elementos en Mis postulaciones en modo oscuro). Los grises `slate-400/500` medían de 2.5:1 a 3.9:1, y los dorados `#937000`, `#9A7100` y `#987200` en texto chico de 3.5:1 a 4.4:1. | `slate-400` y `slate-500` cambian de tono según el modo, con variables CSS en `estilos.css` (solo se usan como texto). Quedan en 4.9:1 o más en claro y 4.6:1 o más en oscuro. Los dorados pequeños pasan a `#806000` (5.0:1), con `#D4AF36` en oscuro (4.6:1). |
| **El nombre accesible no incluía el texto visible** (WCAG 2.5.3): menú lateral, barra móvil, logo y botón de perfil. | El `aria-label` solo se usa cuando no hay texto visible (barra compacta); el texto completo queda como `title` o en un `sr-only`. |
| La tarjeta de vacante era `<article role="button">`, un rol que `article` no admite, y los títulos saltaban de h1 a h3. | La tarjeta es `<div role="button">` y los títulos pasan a h2. |
| **Rendimiento del login: 73** (FCP 4.0 s, LCP 4.9 s). | Cuatro cambios (detalle abajo). |

Cambios en el rendimiento del login:

1. **Compresión gzip en nginx:** se dejan de transferir 325 KiB.
2. **Páginas y SignalR con carga diferida** (`React.lazy` e `import()`): el JavaScript inicial bajó de 109 KB a 66 KB comprimido.
3. **Logo y favicon ligeros:** el logo en WebP pesa 6 KB y el favicon de 64 px, 5 KB. Antes se usaba un PNG de 85 KB para los dos.
4. **Fuente Inter servida desde el propio sitio:** un archivo `.woff2` variable de 48 KB (licencia SIL OFL), precargado. Así se evita la conexión a Google Fonts, que bloqueaba el primer pintado.

## Cómo repetirlo

En una carpeta fuera del repo:

```powershell
npm i playwright-core@1 axe-core@4 puppeteer-core lighthouse@12
docker compose up -d --build frontend
node <repo>/docs/pruebas/auditoria-axe.mjs salida
node <repo>/docs/pruebas/auditoria-lighthouse.mjs salida
```

Las dos auditorías inician sesión con los usuarios sembrados (`candidato1@nextalent.mx`, `reclutador1@empresa1.mx`, `admin@nextalent.mx`). Lighthouse deja además un reporte HTML por pantalla en la carpeta de salida.

**Nota:** el puntaje de rendimiento varía unos ±3 puntos según la carga de la computadora; por eso se toma la mediana de 3 corridas.
