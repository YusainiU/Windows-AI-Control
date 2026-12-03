#Requires -Version 5.1
param()
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Windows.Forms,System.Drawing
$root=$PSScriptRoot
$dest=Join-Path $env:LOCALAPPDATA 'Windows-AI-Control-App'
$form=New-Object Windows.Forms.Form
$form.Text='Windows AI Control Setup | Protected preview'
$form.Size=New-Object Drawing.Size(650,470)
$form.StartPosition='CenterScreen'
$panel=New-Object Windows.Forms.FlowLayoutPanel
$panel.Dock='Fill'
$panel.FlowDirection='TopDown'
$panel.WrapContents=$false
$panel.Padding=New-Object Windows.Forms.Padding(18)
$form.Controls.Add($panel)
$heading=New-Object Windows.Forms.Label
$heading.Text='Windows AI Control | 0.1.0-beta.1 (development)'
$heading.Font=New-Object Drawing.Font('Segoe UI',15)
$heading.AutoSize=$true
$panel.Controls.Add($heading)
$info=New-Object Windows.Forms.Label
$info.Text="Install or update a reviewed local copy. Uninstall preserves reports, backups and Windows policy values. Disable monitoring before updating."
$info.Size=New-Object Drawing.Size(580,55)
$panel.Controls.Add($info)
$status=New-Object Windows.Forms.TextBox
$status.Multiline=$true
$status.ReadOnly=$true
$status.ScrollBars='Vertical'
$status.Size=New-Object Drawing.Size(580,150)
$buttons=New-Object Windows.Forms.FlowLayoutPanel
$buttons.Size=New-Object Drawing.Size(580,85)
$panel.Controls.Add($buttons)
$panel.Controls.Add($status)
function Add-SetupButton($label,$action){
 $button=New-Object Windows.Forms.Button
 $button.Text=$label
 $button.AutoSize=$true
 $button.Tag=$action
 $button.Add_Click({
 param($sender,$eventArgs)
 try{
 $action=[string]$sender.Tag
 if($action -eq 'Launch'){
 if(!(Test-Path -LiteralPath (Join-Path $dest 'Launch-GUI.cmd'))){throw 'Install first'}
 Start-Process -FilePath (Join-Path $dest 'Launch-GUI.cmd')
 return
 }
 if($action -eq 'Shortcuts'){
 & (Join-Path $root 'scripts/Shortcuts.ps1')
 $status.Text='Shortcuts created or already present.'
 return
 }
 if([Windows.Forms.MessageBox]::Show("Run $action? Close the installed application first.",'Confirm setup','YesNo','Warning') -ne 'Yes'){return}
 $buttons.Enabled=$false
 $status.Text="Running $action..."
 $form.Refresh()
 if($action -in @('Update','Uninstall') -and [IO.Path]::GetFullPath($root).TrimEnd('\') -eq [IO.Path]::GetFullPath($dest).TrimEnd('\')){throw 'Use Setup.cmd from a separate reviewed checkout for maintenance.'}
 $scriptPath=Join-Path $root ("scripts/"+$action+".ps1")
 $status.Text=(& $scriptPath *>&1 | Out-String)
 if($action -eq 'Uninstall'){& (Join-Path $root 'scripts/Shortcuts.ps1') -Remove}
 }catch{$status.Text=$_.Exception.Message}finally{$buttons.Enabled=$true}
 })
 $buttons.Controls.Add($button)
}
Add-SetupButton 'Install' 'Install'
Add-SetupButton 'Update' 'Update'
Add-SetupButton 'Uninstall' 'Uninstall'
Add-SetupButton 'Create shortcuts' 'Shortcuts'
Add-SetupButton 'Launch' 'Launch'
[void]$form.ShowDialog()
