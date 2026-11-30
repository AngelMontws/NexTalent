# NexTalent: Frontend

React 18 + Vite + TypeScript + Tailwind. Todo el código propio (componentes, funciones, tipos y estados) está nombrado y comentado en español.

## Cómo correrlo

**Con Docker (lo normal):** desde la raíz, `docker compose up -d --build` lo levanta en `http://localhost:5173`. Vite compila la aplicación y nginx la sirve (`docker/frontend/`). nginx también reenvía `/api`, `/hubs` y `/whatsapp` al gateway.

**Para desarrollar con recarga en caliente** (Node.js 20 o superior):

```bash
docker compose stop frontend   # libera el puerto 5173
cd frontend
npm ci
npm run dev
```

Vite reenvía `/api`, `/hubs` (WebSocket) y `/whatsapp` al gateway en `http://localhost:5000` (`vite.config.ts`), así que no hace falta CORS. `npm run build` compila la versión de producción en `dist/`.

| Variable de compilación | Efecto |
|---|---|
| `VITE_SIMULADOR_WHATSAPP=true` | Muestra el simulador de WhatsApp en la compilación de producción. El compose la activa porque los servicios corren en `Development`. En `npm run dev` siempre se muestra. |

Las cuentas de prueba están en el [README principal](../README.md#cuentas-de-prueba).

## Qué está conectado

Todas las pantallas usan los servicios reales. No quedan datos de demostración.

| Pantalla | Rol | API |
|---|---|---|
| Inicio de sesión y registro (candidato o empresa con RFC) | Todos | `/api/auth`, `/api/empresas/registro` (Identidad) |
| Buscar vacantes: filtros, % de coincidencia, requeridas y deseables, vacantes similares (`/vacantes?similar=<id>`) | Candidato | `/api/vacantes` (Vacantes) |
| Postular (con CV opcional) y Mis postulaciones con historial | Candidato | `/api/postulaciones` |
| Estatus en tiempo real | Candidato y reclutador | SignalR `/hubs/estatus` |
| Mi cuenta: perfil, CURP, domicilio, habilidades, proponer habilidades, CV en PDF y WhatsApp | Candidato | `/api/perfil`, `/api/habilidades`, `/whatsapp` |
| Tablero: mover etapa con motivo, historial, CV, filtros por habilidad, coincidencia y salario | Reclutador | `/api/postulaciones`, `/api/perfil/{id}` |
| Publicar vacante, ver su vencimiento, renovar 30 días y cerrar | Reclutador | `/api/vacantes` |
| Notificaciones: nuevas postulaciones y vacantes por vencer | Reclutador | `/api/notificaciones` |
| Empresas por verificar y habilidades propuestas | Administrador | `/api/empresas`, `/api/habilidades` |

El rol sale del token (claim `role`). La sesión vive en `sessionStorage` (`nextalent-token`) y dura `JWT_EXPIRES_MINUTES`.

## Archivos

| Ruta | Qué hace |
|---|---|
| `src/principal.tsx` | Monta la aplicación |
| `src/Aplicacion.tsx` | Navegación por rol, barra lateral acoplable, barra inferior móvil y modo oscuro |
| `src/contexto/ContextoAplicacion.tsx` | Estado compartido: sesión, vacantes, catálogo, perfil, postulaciones, avisos y SignalR |
| `src/api/*.ts` | Un módulo por servicio; `cliente.ts` agrega el token y convierte los errores del servidor en mensajes |
| `src/tipos.ts` | Tipos de vacantes, postulaciones, perfiles y avisos |
| `src/datos.ts` | Formato de fechas y salarios, y cálculo de coincidencia (solo habilidades requeridas, RN-03) |
| `src/paginas/` | Una pantalla por opción del menú |
| `src/componentes/` | Piezas reutilizables: autenticación, CV, vigencia de vacantes, WhatsApp, modales y tarjetas |
| `src/estilos.css` | Tailwind y clases propias (`.boton-principal`, `.campo`, `.panel`, `.insignia`) |

`prototipo/vista-previa-funcional.html` es la demostración HTML original, sin backend; se conserva solo como referencia de diseño.

## Diseño responsivo

Probado en móvil (360–767 px), tableta (768–1023 px) y escritorio (1024 px o más). En móvil la navegación pasa a una barra inferior con contadores. Detalles en `docs/AJUSTES_RESPONSIVOS.md`.

## Accesibilidad y rendimiento

Auditoría del 29/11/2026 en [`../docs/pruebas/accesibilidad-y-rendimiento.md`](../docs/pruebas/accesibilidad-y-rendimiento.md):
- **axe (WCAG 2.1 AA):** 0 fallos en 13 pantallas.
- **Lighthouse móvil:** 91–99 en rendimiento y 100 en accesibilidad.

Para mantenerlo:
- **Texto secundario:** usa `text-slate-400` o `text-slate-500`. Cambian de tono en modo oscuro gracias a las variables `--gris-400` y `--gris-500` de `estilos.css`.
- **Dorado en texto chico:** usa `text-[#806000] dark:text-[#D4AF36]`.
- **Páginas nuevas:** se cargan con `lazy()` en `Aplicacion.tsx`.
- **Fuente:** Inter está en `public/fuentes/`; no se carga desde Google Fonts.

## Nombres que deben permanecer en inglés

No se traducen las instrucciones del lenguaje ni las interfaces de bibliotecas, porque dejarían de funcionar:

| Nombre técnico | Por qué |
| --- | --- |
| `className`, `onClick`, `onChange`, `key`, `children` | Atributos de React/JSX |
| `id`, `type`, `name`, `placeholder`, `aria-label`, `role` | Atributos de HTML |
| `useState`, `useEffect`, `useMemo`, `useCallback` | Funciones de React |
| `localStorage`, `sessionStorage`, `fetch`, `FormData` | APIs del navegador |
| `flex`, `grid`, `bg-*`, `text-*`, `dark:*`, `sm:*`, `lg:*` | Utilidades de Tailwind |
| `scripts`, `dependencies`, `devDependencies` | Claves de `package.json` |

```tsx
// Guarda el dato y vuelve a dibujar el componente cuando cambia.
const [busqueda, establecerBusqueda] = useState('');
```
