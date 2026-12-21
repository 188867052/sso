#!/usr/bin/env bash
# SSO 远端安装脚本：独立服务 sso.service / 端口 8083 / 数据目录 /var/lib/sso，
# 不碰同机上的 quant(8080)、ledger(8081)、jira(8082)。
set -Eeuo pipefail

archive="${1:?deployment archive required}"
release_id="${2:?release id required}"
http_port="${3:?HTTP port required}"

if [[ "$(id -u)" -ne 0 ]]; then
    echo "Run this installer as root." >&2
    exit 1
fi
if [[ ! "$release_id" =~ ^[0-9]{8}T[0-9]{6}Z$ ]]; then
    echo "Invalid release id." >&2
    exit 1
fi
if [[ ! "$http_port" =~ ^[0-9]{1,5}$ ]] || (( http_port < 1 || http_port > 65535 )); then
    echo "Invalid HTTP port." >&2
    exit 1
fi
if [[ "$(uname -m)" != "x86_64" ]]; then
    echo "This bundle requires an x86_64 Linux host." >&2
    exit 1
fi
for command_name in tar systemctl curl openssl; do
    command -v "$command_name" >/dev/null 2>&1 || { echo "Missing command: $command_name" >&2; exit 1; }
done

# 端口隔离：只允本服务自己占用目标端口。
if systemctl is-active --quiet sso.service 2>/dev/null; then
    sso_pid="$(systemctl show -p MainPID --value sso.service)"
else
    sso_pid="0"
fi
occupied="$(ss -ltnpH "sport = :${http_port}" 2>/dev/null | sed -n 's/.*pid=\([0-9][0-9]*\).*/\1/p' | sort -u || true)"
for pid in $occupied; do
    if [[ "$pid" != "$sso_pid" ]]; then
        echo "Port ${http_port} is already bound by pid ${pid}; refusing to take over another service's port." >&2
        exit 1
    fi
done

if ! id sso >/dev/null 2>&1; then
    useradd --system --home-dir /var/lib/sso --shell /sbin/nologin sso
fi
install -d -m 0755 /opt/sso/releases /etc/sso
install -d -o sso -g sso -m 0750 /var/lib/sso

release_dir="/opt/sso/releases/$release_id"
staging_dir="/opt/sso/releases/.${release_id}.staging"
rm -rf -- "$staging_dir"
install -d -m 0755 "$staging_dir"
tar -xzf "$archive" -C "$staging_dir"
if [[ ! -f "$staging_dir/sso" || ! -f "$staging_dir/wwwroot/index.html" ]]; then
    echo "The uploaded bundle is missing the API executable or frontend files." >&2
    rm -rf -- "$staging_dir"
    exit 1
fi
find "$staging_dir" -type d -exec chmod 0755 {} +
find "$staging_dir" -type f -exec chmod 0644 {} +
chmod 0755 "$staging_dir/sso"
chown -R root:root "$staging_dir"
rm -rf -- "$release_dir"
mv -- "$staging_dir" "$release_dir"

# 首次安装：生成两个客户端共享密钥，后续部署不覆盖（业务系统 env 里必须是同一份）。
if [[ ! -f /etc/sso/sso.env ]]; then
    jira_secret="$(openssl rand -hex 32)"
    quant_secret="$(openssl rand -hex 32)"
    umask 077
    cat > /etc/sso/sso.env <<EOF
ASPNETCORE_ENVIRONMENT=Production
ConnectionStrings__Default=Data Source=/var/lib/sso/sso.db;Pooling=True;Default Timeout=30
Sso__Clients__jira__Secret=$jira_secret
Sso__Clients__quant__Secret=$quant_secret
EOF
    chmod 0600 /etc/sso/sso.env
    echo "Generated client secrets in /etc/sso/sso.env — copy each into the matching app env file." >&2
fi

install -m 0644 /tmp/sso.service /etc/systemd/system/sso.service
install -d -m 0755 /etc/systemd/system/sso.service.d
cat > /etc/systemd/system/sso.service.d/listen.conf <<EOF
[Service]
Environment=ASPNETCORE_URLS=http://0.0.0.0:$http_port
EOF

ln -sfn "$release_dir" /opt/sso/current.next
mv -Tf /opt/sso/current.next /opt/sso/current

if systemctl is-active --quiet firewalld; then
    firewall-cmd --permanent "--add-port=${http_port}/tcp"
    firewall-cmd --reload
fi

systemctl daemon-reload
systemctl enable sso.service
systemctl restart sso.service

ready=0
for _ in $(seq 1 30); do
    if curl --fail --silent "http://127.0.0.1:${http_port}/api/health" >/dev/null; then
        ready=1
        break
    fi
    sleep 1
done
if [[ "$ready" -ne 1 ]]; then
    systemctl --no-pager --full status sso.service || true
    journalctl -u sso.service -n 60 --no-pager || true
    exit 1
fi

mapfile -t old_releases < <(ls -1dt /opt/sso/releases/*/ 2>/dev/null | tail -n +4 || true)
for dir in "${old_releases[@]:-}"; do
    [[ -n "$dir" ]] && rm -rf -- "$dir"
done

echo "Deployment ready: http://$(hostname -I | awk '{print $1}'):${http_port}"
echo "API health: http://127.0.0.1:${http_port}/api/health"
echo "SQLite data: /var/lib/sso/sso.db"
