# Guía Paso a Paso — Despliegue Automático de NexTalent en Azure VM + Azure SQL

Esta guía conecta tu repositorio de GitHub (`main`) con una **Máquina Virtual Ubuntu en Azure** usando `docker-compose.azure.yml`, tu base de datos **Azure SQL (`NextTalentBD`)**, **HTTPS automático con Caddy** y despliegue automático con **GitHub Actions**.

---

## Parte A — Crear la Máquina Virtual en Azure Portal (Azure for Students)

1. Entra a [portal.azure.com](https://portal.azure.com) y busca **Máquinas virtuales (Virtual machines)** → **+ Crear** → **Máquina virtual de Azure**.
2. En la pestaña **Aspectos básicos (Basics)**:
   * **Grupo de recursos:** elige el mismo grupo donde tienes `nexttalent.database.windows.net` (o crea uno nuevo, ej. `rg-nextalent`).
   * **Nombre de la máquina virtual:** `vm-nextalent`
   * **Región:** la **misma región** que tu servidor Azure SQL (reduce latencia a < 2 ms).
   * **Imagen:** `Ubuntu Server 24.04 LTS - x64 Gen2`
   * **Tamaño:** `Standard_B2s` (2 vCPU, 4 GB RAM) o `Standard_B2ms` (2 vCPU, 8 GB RAM — recomendada para compilar .NET y Vite rápido sin quedarse sin RAM).
   * **Tipo de autenticación:** **Clave pública SSH**
   * **Nombre de usuario:** `azureuser`
   * **Origen de clave pública SSH:** `Generar nuevo par de claves` → nombre `nextalent-vm-key`.
   * **Puertos de entrada públicos:** marca **SSH (22)**, **HTTP (80)** y **HTTPS (443)**.
3. En la pestaña **Discos (Disks)**:
   * Deja SSD estándar o Premium de **30 GB** (suficiente para Docker + imágenes .NET/Node).
4. Haz clic en **Revisar y crear** → **Crear**.
5. En la ventana emergente, haz clic en **Descargar clave privada y crear recurso** (`nextalent-vm-key.pem`). **Guárdala bien**: la usarás para entrar por SSH y para GitHub Actions.

---

## Parte B — Activar DNS gratuito de Azure (para HTTPS automático) y Firewall de Azure SQL

1. Una vez creada `vm-nextalent`, entra al recurso y copia su **Dirección IP pública** (ej. `20.xx.xx.xx`).
2. En el resumen de `vm-nextalent`, haz clic en **Nombre DNS → Configurar**:
   * En **Etiqueta de nombre DNS**, escribe un nombre único en minúsculas (ej. `nextalent-ipn`).
   * Guarda. Azure te dará gratis un dominio HTTPS válido, por ejemplo: `nextalent-ipn.eastus.cloudapp.azure.com`.
3. Abre tu recurso **SQL Server** (`nexttalent.database.windows.net`) → **Seguridad → Redes (Networking)**:
   * Marca **"Permitir que los servicios y recursos de Azure accedan a este servidor"**.
   * Agrega además una regla de firewall con la **IP pública** de `vm-nextalent` (`Inicio` = IP VM, `Fin` = IP VM) y haz clic en **Guardar**.

---

## Parte C — Preparar la VM Ubuntu (solo se hace UNA vez)

1. Desde PowerShell en tu PC, ajusta permisos de la llave descargada y conéctate por SSH:
   ```powershell
   icacls "$env:USERPROFILE\Downloads\nextalent-vm-key.pem" /inheritance:r /grant:r "$($env:USERNAME):R"
   ssh -i "$env:USERPROFILE\Downloads\nextalent-vm-key.pem" azureuser@<IP_PUBLICA_O_DNS_VM>
   ```
2. Dentro de la VM Ubuntu, instala Docker, Docker Compose, Git y `sqlcmd`:
   ```bash
   sudo apt-get update
   sudo apt-get install -y ca-certificates curl gnupg git

   # Instalar Docker oficial + Compose v2
   curl -fsSL https://get.docker.com | sudo sh
   sudo usermod -aG docker $USER

   # Instalar sqlcmd (mssql-tools18) para migraciones automáticas en Azure SQL
   curl -fsSL https://packages.microsoft.com/keys/microsoft.asc | sudo gpg --dearmor -o /usr/share/keyrings/microsoft-prod.gpg
   echo "deb [arch=amd64 signed-by=/usr/share/keyrings/microsoft-prod.gpg] https://packages.microsoft.com/ubuntu/24.04/prod noble main" | sudo tee /etc/apt/sources.list.d/mssql-release.list
   sudo apt-get update
   sudo ACCEPT_EULA=Y apt-get install -y mssql-tools18 unixodbc-dev

   # Agregar 2 GB de swap (evita falta de RAM al compilar .NET y Vite en B2s)
   sudo fallocate -l 2G /swapfile && sudo chmod 600 /swapfile && sudo mkswap /swapfile && sudo swapon /swapfile
   echo '/swapfile none swap sw 0 0' | sudo tee -a /etc/fstab
   ```
3. Cierra y vuelve a abrir tu sesión SSH (`exit` y vuelve a entrar con `ssh ...`) para que el grupo `docker` surta efecto.
4. Clona el repositorio en `/opt/nextalent` y crea el archivo `.env`:
   ```bash
   sudo mkdir -p /opt/nextalent
   sudo chown -R $USER:$USER /opt/nextalent
   git clone https://github.com/AngelMontws/NexTalent.git /opt/nextalent
   cd /opt/nextalent
   cp .env.azure.example .env
   nano .env
   ```
   *(Si tu repositorio de GitHub es privado, crea primero un Personal Access Token de solo lectura o una Deploy Key SSH en la VM).*
5. Dentro de `nano .env`, llena:
   * `APP_DOMAIN=<tu-dns>.cloudapp.azure.com` (o `:80` si solo usarás IP sin HTTPS)
   * `FRONTEND_URL=https://<tu-dns>.cloudapp.azure.com`
   * `AZURE_SQL_PASSWORD` y `AZURE_SQL_CONNECTION_STRING` (con tu usuario/contraseña de `NextTalentBD`)
   * `RABBITMQ_PASSWORD`, `JWT_KEY` (32+ caracteres) e `INTERNO_API_KEY` (32+ caracteres).
   * Guarda con `Ctrl+O`, `Enter`, `Ctrl+X`.
6. Haz el primer arranque manual para verificar que todo suba bien:
   ```bash
   docker compose -f docker-compose.azure.yml up -d --build
   docker compose -f docker-compose.azure.yml ps -a
   curl -i http://127.0.0.1:5000/health
   ```
   Luego abre `https://<tu-dns>.cloudapp.azure.com` en tu navegador.

---

## Parte D — Conectar GitHub Actions (despliegue automático al hacer commit/merge en `main`)

1. En tu repositorio de GitHub (`AngelMontws/NexTalent`), ve a **Settings → Secrets and variables → Actions → New repository secret**.
2. Crea exactamente estos **3 secretos**:

   | Nombre del secreto | Valor |
   |---|---|
   | `AZURE_VM_HOST` | La IP pública o DNS de tu VM (ej. `nextalent-ipn.eastus.cloudapp.azure.com`) |
   | `AZURE_VM_USER` | `azureuser` |
   | `AZURE_VM_SSH_KEY` | El contenido **completo** del archivo `nextalent-vm-key.pem` (incluyendo `-----BEGIN RSA PRIVATE KEY-----` hasta `-----END RSA PRIVATE KEY-----`) |

3. Sube tu rama `main` a GitHub (`git push origin main`).
4. Ve a la pestaña **Actions** en GitHub: verás ejecutarse **"Desplegar NexTalent en Azure VM"** automáticamente. Cada vez que hagas push o merge a `main`, tu página y tu base de datos en Azure se actualizarán solas.
