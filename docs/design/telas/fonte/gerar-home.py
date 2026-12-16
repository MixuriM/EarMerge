"""Gera os PNG do mockup da Home a partir de home.html, com o Edge em modo headless.

Uso (na raiz do repositório): python docs/design/telas/fonte/gerar-home.py
Precisa do Pillow (PIL). Só desenho: não abre o app, não usa áudio e não grava fora de
docs/design/telas e da pasta temporária. Usa um perfil temporário do Edge (--user-data-dir),
para não mexer no Edge do usuário.
"""
import subprocess
import sys
import tempfile
import time
from pathlib import Path

from PIL import Image

EDGE = r"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe"
HTML = Path(__file__).resolve().parent / "home.html"
SAIDA = Path(__file__).resolve().parents[1]
PERFIL = tempfile.mkdtemp(prefix="earmerge-mockup-")
MAGENTA, CIANO = (255, 0, 255), (0, 255, 255)


def url(**p):
    return HTML.as_uri() + "?" + "&".join(f"{k}={v}" for k, v in p.items())


def shot(destino, largura, altura, **p):
    base = [EDGE, "--headless=new", "--disable-gpu", "--hide-scrollbars", "--force-device-scale-factor=1",
            f"--user-data-dir={PERFIL}", "--no-first-run", "--virtual-time-budget=3000",
            f"--window-size={largura},{altura}", f"--screenshot={destino}", url(**p)]
    Path(destino).unlink(missing_ok=True)
    subprocess.run(base, capture_output=True, text=True, timeout=90)
    # O Edge pode devolver o controle antes de gravar o PNG: espera o arquivo aparecer e parar de crescer.
    ultimo = -1
    for _ in range(100):
        tam = Path(destino).stat().st_size if Path(destino).exists() else -1
        if tam > 0 and tam == ultimo:
            return
        ultimo = tam
        time.sleep(0.3)
    sys.exit(f"o Edge não gravou {destino}")


def marca(img, coluna, cor):
    """Linha (y) do pixel de medida na coluna dada, ou None."""
    for y in range(img.height):
        if img.getpixel((coluna, y))[:3] == cor:
            return y
    return None


def medir(w, **p):
    """Renderiza uma janela alta com a marca e devolve a linha do fim da página."""
    tmp = Path(PERFIL) / "medida.png"
    shot(tmp, w, 3000, w=w, marcas=1, cheia=1, **p)
    img = Image.open(tmp).convert("RGB")
    return marca(img, 0, MAGENTA), None


def foto(nome, w, h, **p):
    shot(SAIDA / nome, w, h, w=w, h=h, **p)
    tam = Image.open(SAIDA / nome).size
    print("ok", nome, tam)
    if tam != (w, h):
        sys.exit(f"tamanho errado em {nome}: {tam}, esperado {(w, h)}")


# 1. Confere, no PNG de 720 por 440, que nada fica cortado: as últimas 16 linhas têm de ser só fundo.
# (O JS do Edge headless mede o layout antes de a janela ter o tamanho final, então a conferência é na imagem.)
def so_fundo(img, linhas=16):
    fundo = img.getpixel((img.width // 2, img.height - 1))[:3]
    return all(img.getpixel((x, y))[:3] == fundo
               for y in range(img.height - linhas, img.height) for x in range(0, img.width, 2))


for tema in ("escuro", "claro"):
    for sessao in (0, 1):
        tmp = Path(PERFIL) / "cabe.png"
        shot(tmp, 720, 440, tema=tema, w=720, sessao=sessao)
        ok = so_fundo(Image.open(tmp).convert("RGB"))
        print(f"720x440 tema={tema} sessao={sessao}: {'cabe, com folga embaixo' if ok else 'CORTADO'}")
        if not ok:
            sys.exit("a Home não cabe em 720 por 440: ajustar o desenho")

# 2. Gera as telas.
for tema in ("escuro", "claro"):
    foto(f"home-{tema}.png", 1000, 720, tema=tema)
    foto(f"home-minimo-720x440-{tema}.png", 720, 440, tema=tema)
    foto(f"home-sessao-ativa-{tema}.png", 1000, 720, tema=tema, sessao=1)
    foto(f"home-caixa-desmarcada-{tema}.png", 1000, 720, tema=tema, caixa=0)
    fim, _ = medir(1000, tema=tema)
    foto(f"home-pagina-completa-{tema}.png", 1000, fim + 1, tema=tema, cheia=1)
    fim, _ = medir(1000, tema=tema, vista="geral")
    foto(f"configuracoes-geral-mostrar-home-{tema}.png", 1000, fim + 1, tema=tema, cheia=1, vista="geral")
foto("home-sessao-ativa-720x440-escuro.png", 720, 440, tema="escuro", sessao=1)
foto("home-windows10-fundo-solido-claro.png", 1000, 720, tema="claro", win10=1)
