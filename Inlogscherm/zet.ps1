# Zet het plaatje op het vergrendel- en inlogscherm van deze gebruiker (gewone Windows-instelling, geen beheerder nodig)
param([string]$Plaat = (Join-Path $PSScriptRoot 'DIXOS-inlogscherm.png'))
Add-Type -AssemblyName System.Runtime.WindowsRuntime
$m = [System.WindowsRuntimeSystemExtensions].GetMethods()
$op = ($m | Where-Object { $_.Name -eq 'AsTask' -and $_.GetParameters().Count -eq 1 -and $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncOperation`1' })[0]
$ac = ($m | Where-Object { $_.Name -eq 'AsTask' -and $_.GetParameters().Count -eq 1 -and $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncAction' })[0]
[void][Windows.Storage.StorageFile,Windows.Storage,ContentType=WindowsRuntime]; [void][Windows.System.UserProfile.LockScreen,Windows.System.UserProfile,ContentType=WindowsRuntime]
"was:  $([Windows.System.UserProfile.LockScreen]::OriginalImageFile)"
$t = $op.MakeGenericMethod([Windows.Storage.StorageFile]).Invoke($null, @([Windows.Storage.StorageFile]::GetFileFromPathAsync($Plaat))); $t.Wait()
$z = $ac.Invoke($null, @([Windows.System.UserProfile.LockScreen]::SetImageFileAsync($t.Result))); $z.Wait()
"is nu: $([Windows.System.UserProfile.LockScreen]::OriginalImageFile)"
