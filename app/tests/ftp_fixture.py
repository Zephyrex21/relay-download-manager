"""Loopback-only anonymous FTP fixture for one file. No filesystem access."""
import socketserver, socket, threading

def start(data):
    class Session(socketserver.StreamRequestHandler):
        def handle(self):
            def reply(msg): self.wfile.write((msg+"\r\n").encode("ascii"))
            passive=None
            reply("220 Fixture")
            try:
                for raw in self.rfile:
                    verb=raw.decode("ascii").split()[0]
                    if verb=="USER": reply("331 Password")
                    elif verb=="PASS": reply("230 Welcome")
                    elif verb=="PWD": reply('257 "/"')
                    elif verb=="SIZE": reply("213 "+str(len(data)))
                    elif verb in ("TYPE","CWD","OPTS"): reply("200 OK")
                    elif verb in ("PASV","EPSV"):
                        passive=socket.create_server(("127.0.0.1",0))
                        passive.settimeout(8)
                        port=passive.getsockname()[1]
                        reply(f"227 Entering Passive Mode (127,0,0,1,{port//256},{port%256})" if verb=="PASV" else f"229 Entering Extended Passive Mode (|||{port}|)")
                    elif verb=="RETR" and passive:
                        reply(f"150 Opening binary mode ({len(data)} bytes)")
                        conn,_=passive.accept()
                        with conn: conn.sendall(data)
                        reply("226 Complete")
                    elif verb=="QUIT": reply("221 Bye");break
                    else:reply("502 Unsupported")
            finally:
                if passive:passive.close()
    server=socketserver.ThreadingTCPServer(("127.0.0.1",0),Session)
    server.daemon_threads=True
    threading.Thread(target=server.serve_forever,daemon=True).start()
    return server
