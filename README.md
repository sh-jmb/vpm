# Pacotes Para o Vrchat

Repositório VPM para o ALCOM / VCC.

**Endereço da lista:** `https://sh-jmb.github.io/vpm/index.json`

## Pacotes
- **Chuva no Corpo**: gotas de chuva animadas e pele molhada para avatares de VRChat (só PC).
  Depois de instalar, abra `Tools > Chuva no Corpo` no Unity.
  O menu dentro do jogo usa o [VRCFury](https://vrcfury.com), que é instalado junto. Antes, adicione o repositório oficial dele no ALCOM: `https://vcc.vrcfury.com`

## Publicar uma versão nova
1. Altere os arquivos em `Packages/com.shjmb.chuva-no-corpo`.
2. Aumente `version` no `package.json` (ex.: `1.0.0` para `1.0.1`) e anote no `CHANGELOG.md`.
3. Faça commit e push na `main`. O resto é automático.

Não apague nem recrie os arquivos `.meta`: é por eles que o Unity mantém o shader ligado nos materiais.

## Licença
Uso gratuito em avatares próprios e em comissões pagas, com este crédito:

> Chuva no Corpo por sh-jmb (https://github.com/sh-jmb/vpm)

Vender, redistribuir ou publicar versões modificadas exige autorização. Os termos completos estão em [LICENSE](LICENSE).
