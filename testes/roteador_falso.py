"""Imita a conversa do ER605, para testar sem tocar no roteador de verdade. Uso: roteador_falso.py porta cert.pem chave.pem"""
import http.server, json, secrets, ssl, sys, urllib.parse
def primo():
    while True:
        p = secrets.randbits(512) | (3 << 510) | 1
        if p % 65537 != 1 and all(pow(secrets.randbelow(p - 3) + 2, p - 1, p) == 1 for _ in range(12)): return p
P, Q = primo(), primo(); N = P * Q; D = pow(65537, -1, (P - 1) * (Q - 1))
SENHA = 'Senha-certa&1%'; E = dict(modo='ok', stok=None, sessoes=0, tentativas=0)
F = dict(modo=dict(enable='off', filter_mode='black', interfaces=['ALL'], host_mac='AA-BB-CC-00-00-01'), lista=[])
class H(http.server.BaseHTTPRequestHandler):
    def log_message(self, *a): pass
    def fala(self, o, cookie=None):
        b = (o if isinstance(o, str) else json.dumps(o)).encode()
        self.send_response(200); self.send_header('Content-Length', str(len(b)))
        if cookie: self.send_header('Set-Cookie', cookie)
        self.end_headers(); self.wfile.write(b)
    def do_GET(self):
        m = self.path.split('/')[-1]
        if m == 'tentativas': return self.fala(str(E['tentativas']))
        if m == 'filtro': return self.fala(F['modo']['enable'] + ' ' + str(len(F['lista'])))
        if m in ('teima', 'aceita'): F['teima'] = m == 'teima'; return self.fala('')
        if m == 'sobra': F['lista'] = [dict(name='MRAABBCC000008', mac='AA-BB-CC-00-00-08')]; return self.fala('')
        if m == 'branco': F['modo']['filter_mode'] = 'white'; return self.fala('')
        if m == 'dormente': F['lista'] = [dict(name='outro', mac='AA-BB-CC-00-00-09')]; return self.fala('')
        E.update(modo=m, tentativas=0); self.fala(str(E['sessoes']))
    def do_POST(self):
        corpo = urllib.parse.parse_qs(self.rfile.read(int(self.headers['Content-Length'])).decode())
        if 'login.html' not in (self.headers.get('Referer') or ''): return self.fala('<h1>Not Found</h1>')
        stok, cam = self.path.split(';stok=')[1].split('/', 1); d = json.loads(corpo['data'][0]) if 'data' in corpo else {}
        if cam == 'locale?form=lang': return self.fala({'result': {'uptime': 565651}, 'error_code': '0'})
        if cam == 'login?form=login' and d['method'] == 'get': return self.fala({'result': {'password': ['%0256X' % N, '010001']}, 'error_code': '0'})
        if cam == 'login?form=login':
            E['tentativas'] += 1
            if E['modo'] == 'ocupado': return self.fala({'error_code': '710', 'result': {'logined_user': 'admin'}})
            if E['modo'] == 'tropeco': return self.fala({'error_code': '700'})
            claro = pow(int(d['params']['password'], 16), D, N).to_bytes(128, 'big').rstrip(b'\0').decode()
            if E['modo'] == 'trocou' or claro != SENHA + '_565651': return self.fala({'error_code': '700', 'result': {'failureCount': 1, 'attemptsAllowed': 9}})
            E['stok'] = secrets.token_hex(16); E['sessoes'] += 1
            return self.fala({'result': {'stok': E['stok']}, 'error_code': '0'}, 'sysauth=abc; path=/')
        if stok != E['stok'] or 'sysauth=abc' not in (self.headers.get('Cookie') or ''): return self.fala({'error_code': 704})
        if cam == 'admin/system?form=logout': E['sessoes'] -= 1; E['stok'] = None; return self.fala({'error_code': '0'})
        if cam == 'admin/dhcps?form=client':
            if E['modo'] == 'estranho': return self.fala({'result': [{'macaddr': '02-00-00-00-00-04', 'ipaddr': '1.1.1.1'}], 'error_code': '0'})
            return self.fala({'result': [dict(name=n, macaddr=m, ipaddr='192.168.1.9', leasetime='1:2:3', interface='LAN') for n, m in
                [('A23-de-Ana', '02-00-00-00-00-04'), ('--', '18-0B-1B-00-00-01'), *([tuple(sys.argv[4].split(','))] if len(sys.argv) > 4 else []), ('Redmi-Note-11', '02:00:00:00:00:07')]], 'error_code': '0'})
        if cam == 'admin/mac_filter?form=mode':
            if d['method'] == 'set':
                if not isinstance(d['params']['interfaces'], str) or F.get('teima'): return self.fala({'error_code': '4004'})
                F['modo'].update(d['params'], interfaces=[d['params']['interfaces']])
            return self.fala({'result': F['modo'], 'error_code': '0'})
        if cam == 'admin/mac_filter?form=black_list':
            if d['method'] == 'add': F['lista'].append(d['params']['new']); return self.fala({'result': d['params']['new'], 'error_code': '0'})
            if d['method'] == 'delete':
                F['lista'] = [x for x in F['lista'] if x['name'] != d['params']['key']]; return self.fala({'result': [{'index': '0', 'success': True}], 'error_code': '0'})
            return self.fala({'result': F['lista'] or {}, 'error_code': '0'})
        self.fala('<h1>Not Found</h1>')
s = http.server.HTTPServer(('127.0.0.1', int(sys.argv[1])), H); c = ssl.SSLContext(ssl.PROTOCOL_TLS_SERVER); c.load_cert_chain(sys.argv[2], sys.argv[3])
s.socket = c.wrap_socket(s.socket, server_side=True); s.serve_forever()
