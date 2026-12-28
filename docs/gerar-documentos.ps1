# Gera docs/arquitetura.png e docs/escolha-do-banco.pdf a partir das fontes .svg e .html desta pasta.
# Uso, na raiz do repositorio:
#   powershell -NoProfile -ExecutionPolicy Bypass -File docs/gerar-documentos.ps1
# Usa so o Microsoft Edge do Windows, sem rede. Texto em ASCII: o PowerShell 5.1 le UTF-8 sem BOM com acentos errados.
$ErrorActionPreference = 'Stop'

function Sair([string]$mensagem) {
    [Console]::Error.WriteLine("ERRO: $mensagem")
    exit 1
}

$edge = @(${env:ProgramFiles(x86)}, $env:ProgramFiles, $env:LOCALAPPDATA) |
    Where-Object { $_ } |
    ForEach-Object { Join-Path $_ 'Microsoft\Edge\Application\msedge.exe' } |
    Where-Object { Test-Path -LiteralPath $_ } |
    Select-Object -First 1
if (-not $edge) { Sair 'Microsoft Edge nao encontrado. Instale o Edge e rode de novo.' }

# Perfil proprio: com o Edge aberto, sem isso a chamada iria para a janela do usuario e nada seria gerado.
$perfil = Join-Path ([IO.Path]::GetTempPath()) ('gerar-documentos-' + [guid]::NewGuid().ToString('N'))

function Gerar([string]$fonte, [string]$saida, [string[]]$opcoes) {
    $origem = Join-Path $PSScriptRoot $fonte
    $destino = Join-Path $PSScriptRoot $saida
    if (-not (Test-Path -LiteralPath $origem)) { Sair "Falta a fonte docs/$fonte." }
    # Apaga antes: se a geracao falhar, o arquivo antigo nao passa por novo.
    if (Test-Path -LiteralPath $destino) {
        try { Remove-Item -LiteralPath $destino -Force }
        catch { Sair "docs/$saida esta aberto em outro programa. Feche-o e rode de novo." }
    }

    $argumentos = @(
        '--headless=new', '--disable-gpu', '--no-first-run', '--disable-extensions', '--disable-background-networking',
        "--user-data-dir=`"$perfil`"") + ($opcoes -replace 'SAIDA', $destino) + "`"$(([Uri]$origem).AbsoluteUri)`""
    $processo = Start-Process -FilePath $edge -ArgumentList $argumentos -PassThru -WindowStyle Hidden
    $null = $processo.Handle   # sem isso, ExitCode volta vazio no PowerShell 5.1
    if (-not $processo.WaitForExit(60000)) {
        $processo.Kill()
        Sair "O Edge nao terminou docs/$saida em 60 segundos."
    }
    if ($processo.ExitCode -ne 0) { Sair "O Edge saiu com codigo $($processo.ExitCode) ao gerar docs/$saida." }
    if (-not (Test-Path -LiteralPath $destino) -or (Get-Item -LiteralPath $destino).Length -eq 0) {
        Sair "O Edge terminou, mas docs/$saida nao apareceu."
    }
    Write-Output "Gerado: docs/$saida"
}

try {
    # O tamanho da janela e o mesmo do atributo width/height do SVG.
    Gerar 'arquitetura.svg' 'arquitetura.png' @(
        '--hide-scrollbars', '--force-device-scale-factor=2', '--window-size=1680,1090', '--screenshot="SAIDA"')
    Gerar 'escolha-do-banco.html' 'escolha-do-banco.pdf' @('--no-pdf-header-footer', '--print-to-pdf="SAIDA"')
}
finally {
    # O Edge pode segurar arquivos do perfil por instantes depois de sair.
    for ($i = 0; $i -lt 20 -and (Test-Path -LiteralPath $perfil); $i++) {
        Remove-Item -LiteralPath $perfil -Recurse -Force -ErrorAction SilentlyContinue
        if (Test-Path -LiteralPath $perfil) { Start-Sleep -Milliseconds 250 }
    }
}
