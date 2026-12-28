"""Monta o index.json (lista do ALCOM/VCC) a partir dos zips das Releases."""
import hashlib, json, pathlib, sys, zipfile

def montar(pasta, repo):
    dono, nome = repo.split("/")
    pacotes = {}
    for z in sorted(pathlib.Path(pasta).glob("*/*.zip")):
        with zipfile.ZipFile(z) as f:
            m = json.loads(f.read("package.json"))
        m["url"] = f"https://github.com/{repo}/releases/download/{z.parent.name}/{z.name}"
        m["zipSHA256"] = hashlib.sha256(z.read_bytes()).hexdigest()
        pacotes.setdefault(m["name"], {"versions": {}})["versions"][m["version"]] = m
    if not pacotes:
        sys.exit("Nenhuma versao encontrada nas Releases.")
    return {"name": "Pacotes do sh-jmb", "id": f"io.github.{dono}.{nome}",
            "url": f"https://{dono}.github.io/{nome}/index.json", "author": dono, "packages": pacotes}

if __name__ == "__main__":
    pasta, repo, saida = sys.argv[1:]
    d = montar(pasta, repo)
    s = pathlib.Path(saida); s.mkdir(parents=True, exist_ok=True)
    (s / "index.json").write_text(json.dumps(d, indent=2, ensure_ascii=False), encoding="utf-8")
    add = "vcc://vpm/addRepo?url=" + d["url"]
    (s / "index.html").write_text(f"""<!doctype html><html lang="pt-BR"><meta charset="utf-8">
<meta name="viewport" content="width=device-width"><title>{d['name']}</title>
<body style="font:18px system-ui;max-width:40rem;margin:4rem auto;padding:0 1rem">
<h1>{d['name']}</h1><p><a href="{add}">Adicionar ao ALCOM / VCC</a></p>
<p>Ou copie este endereço:</p><p><code>{d['url']}</code></p></body></html>""", encoding="utf-8")
