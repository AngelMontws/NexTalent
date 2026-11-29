// Ayudante de la prueba RNF-09: node rnf09.mjs postular | abrir <id> | mover <id> <Estado>
const G = 'http://localhost:5000/api';
const token = async email => (await (await fetch(`${G}/auth/login`, { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ email, password: 'NexTalent2026!' }) })).json()).accessToken;
const pedir = async (email, ruta, metodo, cuerpo) => {
  const r = await fetch(G + ruta, { method: metodo, headers: { Authorization: `Bearer ${await token(email)}`, ...(cuerpo ? { 'Content-Type': 'application/json' } : {}) }, body: cuerpo ? JSON.stringify(cuerpo) : undefined });
  const t = await r.text(); console.log(`HTTP ${r.status} ${t.slice(0, 160)}`); return t ? JSON.parse(t) : null;
};
const [accion, id, estado] = process.argv.slice(2);
if (accion === 'postular') {
  const b = await (await fetch(`${G}/vacantes?texto=Analista`)).json();
  const p = await pedir('candidato1@nextalent.mx', '/postulaciones', 'POST', { vacanteId: b.items[0].id });
  console.log('ID', p.id ?? p.postulacionId);
} else if (accion === 'abrir') await pedir('reclutador1@empresa1.mx', `/postulaciones/${id}/abrir-perfil`, 'POST');
else if (accion === 'mover') await pedir('reclutador1@empresa1.mx', `/postulaciones/${id}/estado`, 'PATCH', { estado, motivo: null, mensajeCandidato: null });
