"""Check the popup DOM against a local fixture with stubbed extension APIs."""
from pathlib import Path
import subprocess,tempfile,shutil,http.server,threading
root=Path(__file__).resolve().parents[1]
for browser in [Path(r"C:\Program Files\Google\Chrome\Application\chrome.exe"),Path(r"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe"),Path(r"C:\Program Files\BraveSoftware\Brave-Browser\Application\brave.exe")]:
    if not browser.exists():
        print("SKIP",browser.name)
        continue
    with tempfile.TemporaryDirectory(ignore_cleanup_errors=True) as tmp:
        folder=Path(tmp)
        for script in ('popup.js','policy.js'):
            shutil.copyfile(root/'Browser'/script,folder/script)
        gui=(root/'Browser/popup.html').read_text(encoding='utf8')
        bridge="""<script>
        window.addEventListener("error",e=>document.body.setAttribute("data-error",e.message));
        window.addEventListener("unhandledrejection",e=>document.body.setAttribute("data-error",String(e.reason)));
        const cfg={auto:true,groups:{images:false,binary:true},minKB:12,ignored:"mirror.invalid"};
        const sent=[];let resumed=false;
        const fallback={id:8,key:"capture:8:today",start:"today"};
        let notify;
        const session={"capture.8":fallback};
        const original={id:8,paused:true,state:"in_progress",startTime:"today",filename:"track.wav",danger:"safe"};
        chrome.downloads={search:async()=>resumed?[]:[original],resume:async(id)=>{resumed=id===8}};
        chrome.storage={onChanged:{addListener:fn=>notify=fn},session:{get:async()=>({...session}),set:async v=>{Object.assign(session,v);notify(v,"session")},remove:async k=>{delete session[k];notify({[k]:{}},"session")}},local:{get:async()=>cfg,set:async v=>Object.assign(cfg,v)}};
        chrome.action={setBadgeText:async()=>{}};
        chrome.tabs={query:async()=>[{id:91,url:"https://example.invalid"}],sendMessage:async()=>null};
        chrome.permissions={contains:async()=>false};
        chrome.scripting={executeScript:async()=>[{result:["one.pdf","two.jpg"].map(name=>({url:"https://example.invalid/"+name,tag:"A",download:null}))}]};
        chrome.runtime={sendMessage:async()=>({ok:true}),sendNativeMessage:async(host,job)=>{if(job.action==="ping")return {ok:true,version:"9.2.0-dev.1",arch:"x86",running:true,protocol:2};
        if(job.action==="pauseCapture")return {ok:true,state:"Paused",requestId:job.requestId};
        sent.push(job.url);return {ok:true,requestId:job.requestId,name:"one.pdf",folder:"Documents",state:"Paused"}}};
        </script>"""
        check="""<script>
        window.addEventListener("load",async()=>{
          const by=id=>document.getElementById(id);
          if(!by('auto').checked||by('software').checked||!by('binary').checked||by('images').checked||by('minKB').value!=="12")return;
          if(!by("connection").textContent.includes("x86")||by("fallback").hidden)return;
          await by("fallbackList").querySelector("button:last-child").onclick();
          await new Promise(resolve=>setTimeout(resolve,0));
          if(!resumed||!by("fallback").hidden)return;
          document.querySelector("details").open=true;
          by("ignored").value="SAMPLES.invalid";
          await by("saveRules").onclick();
          if(cfg.ignored!=="samples.invalid"||!cfg.groups.binary||cfg.groups.software)return;
          await by("scan").onclick();
          by("type").value="Documents";by("type").onchange();by("all").click();
          await by("send").onclick();
          await new Promise(resolve=>setTimeout(resolve,0));
          if(sent.length!==1 || !sent[0].endsWith('one.pdf') || by("scan").disabled || !by("send").disabled)return;
          if(by('receipt').hidden||by('filename').textContent!=="one.pdf"||!by('destination').textContent.includes('Documents'))return;
          document.body.setAttribute("data-result","passed");
          const report=new XMLHttpRequest();report.open("GET","/passed",false);report.send();
        });
        </script>"""
        html=folder/'index.html'
        html.write_text(gui.replace('<script src="popup.js"></script>',bridge+'<script src="popup.js"></script>'+check),encoding="utf8")
        called=[];done=threading.Event()
        class Local(http.server.BaseHTTPRequestHandler):
            def log_message(self,*args):pass
            def do_GET(self):
                called.append(self.path)
                if self.path=='/passed':
                    done.set();self.send_response(204);self.end_headers();return
                if self.path not in ['/index.html','/popup.js','/policy.js']:
                    self.send_error(404);return
                data=(folder/self.path[1:]).read_bytes()
                self.send_response(200)
                self.send_header("Content-Type","text/javascript" if self.path.endswith(".js") else "text/html")
                self.send_header("Content-Length",str(len(data)))
                self.end_headers();self.wfile.write(data)
        with http.server.ThreadingHTTPServer(('127.0.0.1',0),Local) as site:
            threading.Thread(target=site.serve_forever,daemon=True).start()
            url='http://127.0.0.1:'+str(site.server_port)+'/index.html'
            try:
                result=subprocess.run([browser,'--headless=new','--user-data-dir='+str(folder/'profile'),'--no-first-run','--disable-background-networking','--disable-sync','--screenshot='+str(folder/'popup.png'),url],capture_output=True,creationflags=subprocess.CREATE_NO_WINDOW,timeout=45)
                done.wait(8)
                assert result.returncode==0 and '/passed' in called,(browser.name,result.returncode,called,result.stderr[-240:])
            finally:
                site.shutdown()
        print("PASS",browser.name,"popup UI, settings load/save, file type filter, selection and simulated send",flush=True)
