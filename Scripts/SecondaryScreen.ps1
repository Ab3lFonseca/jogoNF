# Uso: . (Join-Path $PSScriptRoot 'SecondaryScreen.ps1')
# Abre janelas de teste na tela secundária, para não atrapalhar quem está usando a principal.

Add-Type -AssemblyName System.Windows.Forms
if (-not ('TestWindow' -as [type])) {
    Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class TestWindow {
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int height, uint flags);
}
'@
}

function Get-SecondaryScreen {
    [System.Windows.Forms.Screen]::AllScreens | Where-Object { -not $_.Primary } | Select-Object -First 1
}

# A numeração de -monitor depende do Windows: confere onde a janela abriu e, se preciso, a move sem mudar o tamanho.
function Move-ToSecondaryScreen {
    param([Parameter(Mandatory)][System.Diagnostics.Process]$Process)
    $screen = Get-SecondaryScreen
    if (-not $screen) { Write-Host 'Só há uma tela: a janela fica nela.'; return }
    $deadline = (Get-Date).AddSeconds(20)
    while (-not $Process.HasExited -and $Process.MainWindowHandle -eq [IntPtr]::Zero -and (Get-Date) -lt $deadline) {
        Start-Sleep -Milliseconds 100
        $Process.Refresh()
    }
    if ($Process.HasExited -or $Process.MainWindowHandle -eq [IntPtr]::Zero) { Write-Warning 'Janela do jogo não encontrada; posição não conferida.'; return }
    $r = New-Object TestWindow+RECT
    $null = [TestWindow]::GetWindowRect($Process.MainWindowHandle, [ref]$r)
    $center = New-Object System.Drawing.Point ([int](($r.Left + $r.Right) / 2)), ([int](($r.Top + $r.Bottom) / 2))
    if (-not $screen.Bounds.Contains($center)) {
        $x = $screen.WorkingArea.X + [Math]::Max(0, [int](($screen.WorkingArea.Width - ($r.Right - $r.Left)) / 2))
        $flags = 0x0001 -bor 0x0004 -bor 0x0010 # sem mudar tamanho, ordem ou foco
        $null = [TestWindow]::SetWindowPos($Process.MainWindowHandle, [IntPtr]::Zero, $x, $screen.WorkingArea.Y, 0, 0, $flags)
        $null = [TestWindow]::GetWindowRect($Process.MainWindowHandle, [ref]$r)
        Write-Host 'Janela movida para a tela secundária.'
    }
    Write-Host "Janela em ($($r.Left), $($r.Top)) - ($($r.Right), $($r.Bottom)); tela secundária em $($screen.Bounds)."
}
