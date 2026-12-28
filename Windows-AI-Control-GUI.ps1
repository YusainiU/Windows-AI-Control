#Requires -Version 5.1
param([switch]$DevelopmentOperations)
$ErrorActionPreference='Stop'
$desktopAdmin=([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if($PSVersionTable.PSEdition -ne 'Desktop' -or [Threading.Thread]::CurrentThread.ApartmentState -ne 'STA'){throw 'Launch using Windows PowerShell 5.1 with -STA.'}
Add-Type -AssemblyName PresentationFramework,PresentationCore,WindowsBase
Import-Module (Join-Path $PSScriptRoot 'modules/PolicyCatalog.psm1') -Force
Import-Module (Join-Path $PSScriptRoot 'modules/NativeOperationResults.psm1') -Force
$catalog=@(Get-ControlPolicy (Join-Path $PSScriptRoot 'config/ai-policies.json'))
$version=(Get-Content -LiteralPath (Join-Path $PSScriptRoot 'VERSION') -Raw).Trim()
$consumerInstalled=Test-Path -LiteralPath (Join-Path $PSScriptRoot '.windows-ai-control-install')
if($consumerInstalled -and $desktopAdmin){throw 'Open Windows AI Control normally from Start.'}
if($DevelopmentOperations -and ($consumerInstalled -or $desktopAdmin)){
 throw 'Open the development desktop from an unelevated checkout in the disposable environment.'
}
$engine=Join-Path $PSScriptRoot 'windows-ai-control.ps1'
$exe=Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe'
$reports=Join-Path $env:LOCALAPPDATA 'Windows-AI-Control'
[xml]$xaml=@'
<Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" Title="Windows AI Control | Beta" Width="1100" Height="760" MinWidth="780" MinHeight="600" Background="#F3F6FA" FontFamily="Segoe UI" WindowStartupLocation="CenterScreen">
<DockPanel Margin="24">
<StackPanel DockPanel.Dock="Top" Margin="0,0,0,16">
<StackPanel Orientation="Horizontal"><Viewbox Width="48" Height="48" Margin="0,0,12,0"><Canvas Width="64" Height="64"><Rectangle Width="64" Height="64" RadiusX="12" RadiusY="12" Fill="#173B63"/><Path Fill="#FFFFFF" Data="M32,8 L52,16 L50,36 Q46,48 32,56 Q18,48 14,36 L12,16 Z"/><Path Stroke="#173B63" StrokeThickness="5" StrokeStartLineCap="Round" StrokeEndLineCap="Round" Data="M21,32 L29,40 L43,23"/></Canvas></Viewbox><StackPanel VerticalAlignment="Center"><TextBlock Text="Windows AI Control" FontSize="30" FontWeight="SemiBold" Foreground="#142B45"/><TextBlock Name="HeaderVersion" Text="" Foreground="#475569"/></StackPanel></StackPanel>
<CheckBox Name="AdvancedMode" Content="Show advanced tools" Margin="0,8,0,4"/><TextBlock Text="Audit, preview, reports and manual policy guidance" Foreground="#475569" FontSize="15"/>
<TextBlock Text="A matching registry value does not establish whether Windows enforces the setting." TextWrapping="Wrap" Margin="0,8,0,0"/>
</StackPanel>
<TextBlock DockPanel.Dock="Bottom" Name="Status" Text="Consumer beta. Apply and rollback are unavailable." TextWrapping="Wrap" Margin="0,12,0,0"/>
<TabControl Name="Tabs">
<TabItem Header="Start here"><ScrollViewer VerticalScrollBarVisibility="Auto"><StackPanel Margin="24" MaxWidth="720" HorizontalAlignment="Left">
<TextBlock Text="Understand your Windows AI settings" FontSize="26" FontWeight="SemiBold" TextWrapping="Wrap"/>
<TextBlock Text="Start with a scan. Windows AI Control will inspect your settings without changing them." TextWrapping="Wrap" FontSize="16" Margin="0,12"/>
<Button Name="HomeScan" Content="Scan my computer" HorizontalAlignment="Left" Padding="24,12" Margin="0,8"/>
<TextBlock Text="What do the results mean?" FontSize="19" FontWeight="SemiBold" Margin="0,20,0,8"/>
<TextBlock Text="Matches target: the saved setting matches the suggested restriction. Different or not configured: the setting does not match. Neither result proves whether a feature is active." TextWrapping="Wrap" Margin="0,0,0,12"/>
<TextBlock Text="This protected beta cannot switch off AI features through the desktop. No settings are changed by a scan." TextWrapping="Wrap" FontWeight="SemiBold" Margin="0,8"/>
<WrapPanel Margin="0,12"><Button Name="HomePolicies" Content="Show advanced settings" Padding="12,8" Margin="0,0,8,8"/><Button Name="HomeHealth" Content="Check computer compatibility" Padding="12,8" Margin="0,0,8,8"/><Button Name="HomeReports" Content="View saved reports" Padding="12,8" Margin="0,0,8,8"/></WrapPanel>
</StackPanel></ScrollViewer></TabItem>
<TabItem Header="Policies" Name="AdvancedPolicies">
<DockPanel Margin="12">
<WrapPanel DockPanel.Dock="Top" Margin="0,0,0,10">
<TextBlock Text="Profile:" VerticalAlignment="Center" Margin="0,0,8,0"/>
<ComboBox Name="Profile" Width="145" SelectedIndex="0" Margin="0,0,10,0"><ComboBoxItem Content="Recommended"/><ComboBoxItem Content="Maximum"/><ComboBoxItem Content="Privacy"/><ComboBoxItem Content="Custom"/></ComboBox>
<TextBox Name="Search" Width="140" AutomationProperties.Name="Search policies" Margin="3" ToolTip="Filter policy names or profiles"/><Button Name="Refresh" Content="Refresh" Padding="10,7" Margin="3"/><Button Name="Audit" Content="Audit all" ToolTip="Scan all policies and components, regardless of selected rows" Padding="14,7" Margin="3"/>
<Button Name="Check" Content="Check profile" Padding="14,7" Margin="3"/>
<Button Name="Preview" Content="Preview changes" Padding="14,7" Margin="3"/>
<Button Name="NativePreview" Content="Native preview" Padding="14,7" Margin="3" ToolTip="Read-only registry preview for Notepad and Paint policies"/>
<Button Name="Apply" Content="Apply changes" Padding="14,7" Margin="3"/>
</WrapPanel>
<TextBlock DockPanel.Dock="Bottom" Text="Choose Custom and tick eligible policies. Audit all ignores selection. Actual policy changes remain disabled." TextWrapping="Wrap" Margin="0,10,0,0"/>
<StackPanel DockPanel.Dock="Top" Margin="0,0,0,8"><TextBlock Name="SelectionSummary" TextWrapping="Wrap" FontWeight="SemiBold"/><Button Name="ClearSelection" Content="Clear selection" HorizontalAlignment="Left" Padding="8,4" Margin="0,4,0,0"/></StackPanel><DataGrid Name="Policies" AlternatingRowBackground="#F1F5F9" RowBackground="White" GridLinesVisibility="Horizontal" HorizontalGridLinesBrush="#DCE3EB" AutoGenerateColumns="False" IsReadOnly="True" SelectionMode="Extended" SelectionUnit="FullRow" CanUserAddRows="False" HeadersVisibility="Column">
<DataGrid.Columns>
<DataGridTemplateColumn Header="Select" Width="55"><DataGridTemplateColumn.CellTemplate><DataTemplate><CheckBox HorizontalAlignment="Center" IsChecked="{Binding Chosen, Mode=OneWay}" IsEnabled="{Binding CanChoose}" Tag="{Binding Id}"/></DataTemplate></DataGridTemplateColumn.CellTemplate></DataGridTemplateColumn><DataGridTextColumn Header="Setting" Binding="{Binding FriendlyName}" Width="190"/><DataGridTextColumn Header="Local ADMX evidence" Binding="{Binding Evidence}" Width="155"/>
<DataGridTextColumn Header="Registry status" Binding="{Binding Status}" Width="150"/><DataGridTextColumn Header="Profile" Binding="{Binding Profile}" Width="110"/>
<DataGridCheckBoxColumn Header="Audit only" Binding="{Binding Review}" Width="85"/>
<DataGridTextColumn Header="Compatibility / limitations" Binding="{Binding Compatibility}" Width="*"><DataGridTextColumn.ElementStyle><Style TargetType="TextBlock"><Setter Property="TextWrapping" Value="Wrap"/><Setter Property="ToolTip" Value="{Binding Compatibility}"/><Setter Property="Margin" Value="4,3"/></Style></DataGridTextColumn.ElementStyle></DataGridTextColumn>
</DataGrid.Columns>
</DataGrid>
</DockPanel>
</TabItem>
<TabItem Header="Recovery" Name="AdvancedRecovery">
<StackPanel Margin="20">
<TextBlock Text="System Restore and registry recovery" FontSize="22" FontWeight="SemiBold"/>
<TextBlock Text="New changes require a verified restore point. Windows may limit creation frequency. Keep your backups." TextWrapping="Wrap" Margin="0,10,0,12"/>
<WrapPanel>
<Button Name="Protection" Content="Check recovery availability" Padding="14,9" Margin="4"/><Button Name="ListPoints" Content="List restore points" Padding="14,9" Margin="4"/>
<Button Name="CreatePoint" Content="Create restore point" Padding="14,9" Margin="4"/>
<Button Name="Backup" Content="Back up registry" Padding="14,9" Margin="4"/>
<Button Name="Restore" Content="Preview registry rollback" Padding="14,9" Margin="4"/>
<Button Name="ExecuteRestore" Content="Restore selected backup" Padding="14,9" Margin="4"/><Button Name="DevelopmentRecovery" Content="Find development transaction" Visibility="Collapsed" Padding="14,9" Margin="4"/><Button Name="SystemProtection" Content="Open System Protection" Padding="14,9" Margin="4"/><Button Name="DeletePoint" Content="Delete application restore point" Padding="14,9" Margin="4"/>
<Button Name="Wizard" Content="Windows recovery wizard" Padding="14,9" Margin="4"/>
</WrapPanel>
<TextBlock Text="Restore point deletion and full Windows recovery are not yet runtime validated. Do not delete recovery points prematurely." TextWrapping="Wrap" Margin="0,16,0,0"/>
</StackPanel>
</TabItem>
<TabItem Header="Reports and monitoring" Name="AdvancedReports">
<StackPanel Margin="20">
<TextBlock Text="Reports and monitoring" FontSize="22" FontWeight="SemiBold"/>
<WrapPanel Margin="0,12,0,0">
<Button Name="Reports" Content="Open reports folder" Padding="14,9" Margin="4"/>
<TextBlock Text="Retention (days)" VerticalAlignment="Center" Margin="8,0"/><ComboBox Name="Retention" Width="85" SelectedIndex="2" VerticalAlignment="Center"><ComboBoxItem Content="7"/><ComboBoxItem Content="14"/><ComboBoxItem Content="30"/><ComboBoxItem Content="90"/><ComboBoxItem Content="365"/></ComboBox>
<Button Name="ReportInventory" Content="Preview cleanup" Padding="14,9" Margin="4"/>
<Button Name="CleanReports" Content="Clean old reports" Padding="14,9" Margin="4"/>
<Button Name="InspectAdmx" Content="Inspect local ADMX" Padding="14,9" Margin="4"/><Button Name="OfficeCompatibility" Content="Check Office sign-in" Padding="14,9" Margin="4"/>
<Button Name="EnableMonitor" Content="Enable Recommended monitoring" Padding="14,9" Margin="4"/>
<Button Name="DisableMonitor" Content="Disable monitoring" Padding="14,9" Margin="4"/>
</WrapPanel>
<TextBox Name="ReportInventoryText" IsReadOnly="True" TextWrapping="Wrap" Height="220" VerticalScrollBarVisibility="Auto" Margin="0,8"/>
<TextBlock Text="Monitoring is read-only and runs daily at 09:00 while signed in. Use a native Windows installation." TextWrapping="Wrap" Margin="0,12,0,0"/>
</StackPanel>
</TabItem>
<TabItem Header="Operation results"><DockPanel Margin="12"><ProgressBar Name="Progress" DockPanel.Dock="Top" Height="8" IsIndeterminate="False" Margin="0,0,0,10"/><TabControl><TabItem Header="Summary"><DockPanel><StackPanel DockPanel.Dock="Top" Margin="8"><TextBlock Name="ResultTitle" FontSize="23" FontWeight="SemiBold" Text="No operation yet"/><TextBlock Name="ResultSummary" TextWrapping="Wrap" Margin="0,8,0,8"/><Button Name="OpenResult" Content="Open HTML report / Print" HorizontalAlignment="Left" Padding="12,6" IsEnabled="False"/></StackPanel><TextBlock Name="ResultWarnings" DockPanel.Dock="Bottom" TextWrapping="Wrap" Margin="8"/><DockPanel><Expander DockPanel.Dock="Bottom" Header="Selected policy details" IsExpanded="True" Margin="4"><TextBox Name="PolicyDetails" IsReadOnly="True" TextWrapping="Wrap" Height="105" VerticalScrollBarVisibility="Auto"/></Expander><DataGrid Name="ResultPolicies" AlternatingRowBackground="#F1F5F9" RowBackground="White" GridLinesVisibility="Horizontal" HorizontalGridLinesBrush="#DCE3EB" IsReadOnly="True" AutoGenerateColumns="False" CanUserAddRows="False"><DataGrid.Columns><DataGridTextColumn Header="Setting" Binding="{Binding FriendlyName}" Width="190"/><DataGridTextColumn Header="Current value" Binding="{Binding Current}" Width="100"/><DataGridTextColumn Header="Target" Binding="{Binding Target}" Width="70"/><DataGridTextColumn Header="Status / proposed action" Binding="{Binding Outcome}" Width="*"><DataGridTextColumn.ElementStyle><Style TargetType="TextBlock"><Setter Property="Foreground" Value="#334155"/><Style.Triggers><DataTrigger Binding="{Binding Category}" Value="Match"><Setter Property="Foreground" Value="#166534"/></DataTrigger><DataTrigger Binding="{Binding Category}" Value="Different"><Setter Property="Foreground" Value="#92400E"/></DataTrigger></Style.Triggers></Style></DataGridTextColumn.ElementStyle></DataGridTextColumn><DataGridTextColumn Header="Registry value name" Binding="{Binding Name}" Width="180"/></DataGrid.Columns></DataGrid></DockPanel></DockPanel></TabItem><TabItem Header="Discovered components"><DockPanel Margin="8"><TextBlock Name="ComponentSummary" DockPanel.Dock="Top" TextWrapping="Wrap" Margin="0,0,0,8"/><DataGrid Name="Components" AlternatingRowBackground="#F1F5F9" RowBackground="White" GridLinesVisibility="Horizontal" HorizontalGridLinesBrush="#DCE3EB" IsReadOnly="True" AutoGenerateColumns="False" CanUserAddRows="False"><DataGrid.Columns><DataGridTextColumn Header="Category" Binding="{Binding Category}" Width="145"/><DataGridTextColumn Header="Name" Binding="{Binding Name}" Width="*"/><DataGridTextColumn Header="Details / state" Binding="{Binding Detail}" Width="2*"/></DataGrid.Columns></DataGrid></DockPanel></TabItem><TabItem Header="Diagnostics"><TextBox Name="Results" IsReadOnly="True" TextWrapping="Wrap" VerticalScrollBarVisibility="Auto" FontFamily="Consolas" AcceptsReturn="True"/></TabItem></TabControl></DockPanel></TabItem><TabItem Header="System compatibility" Name="AdvancedHealth"><DockPanel Margin="16"><StackPanel DockPanel.Dock="Top"><TextBlock Text="Essential Windows functionality" FontSize="22" FontWeight="SemiBold"/><TextBlock Text="Read-only observations. Stopped services may be normal. These checks do not prove authentication, activation or application functionality." TextWrapping="Wrap" Margin="0,8"/><WrapPanel><Button Name="RunCompatibility" Content="Run compatibility checks" Padding="14,9" Margin="4"/><Button Name="SaveCompatibility" Content="Save baseline / report" Padding="14,9" Margin="4"/><Button Name="CompareCompatibility" Content="Compare baseline" Padding="14,9" Margin="4"/><Button Name="ExportCompatibilityDiff" Content="Export comparison CSV" Padding="14,9" Margin="4" IsEnabled="False"/></WrapPanel><Button Name="NativeReadiness" Content="Check protected execution readiness" HorizontalAlignment="Left" Padding="12,6" Margin="4"/><TextBox Name="NativeReadinessText" IsReadOnly="True" TextWrapping="Wrap" Height="100" VerticalScrollBarVisibility="Auto" Margin="4"/><TextBlock Name="CompatibilitySummary" TextWrapping="Wrap" Margin="0,8"/></StackPanel><DataGrid Name="CompatibilityGrid" IsReadOnly="True" AutoGenerateColumns="False" CanUserAddRows="False" AlternatingRowBackground="#F1F5F9"><DataGrid.Columns><DataGridTextColumn Header="Area" Binding="{Binding Area}" Width="110"/><DataGridTextColumn Header="Check" Binding="{Binding Name}" Width="180"/><DataGridTextColumn Header="Observation" Binding="{Binding State}" Width="210"/><DataGridTextColumn Header="Details" Binding="{Binding Detail}" Width="*"><DataGridTextColumn.ElementStyle><Style TargetType="TextBlock"><Setter Property="TextWrapping" Value="Wrap"/><Setter Property="ToolTip" Value="{Binding Detail}"/></Style></DataGridTextColumn.ElementStyle></DataGridTextColumn></DataGrid.Columns></DataGrid></DockPanel></TabItem><TabItem Header="About"><StackPanel Margin="20"><TextBlock Text="Windows AI Control" FontSize="26" FontWeight="SemiBold"/><TextBlock Name="AboutVersion" Text="" Margin="0,8,0,0"/><TextBlock Text="Scan Windows settings, preview suggested restrictions and view policy guidance in each result. Windows Home enforcement varies by policy." TextWrapping="Wrap" Margin="0,12,0,0"/></StackPanel></TabItem></TabControl>
</DockPanel>
</Window>
'@
$reader=New-Object System.Xml.XmlNodeReader $xaml
$window=[Windows.Markup.XamlReader]::Load($reader)
$script:customIds=@{}
$script:localEvidence=@{}
function Update-CustomSummary {
 $custom=[string]$window.FindName('Profile').SelectedItem.Content -eq 'Custom'
 $ids=@($catalog|Where-Object {$script:customIds.ContainsKey($_.Id) -and !$_.Review}|ForEach-Object {$_.Id})
 $window.FindName('SelectionSummary').Text=if($custom){if($ids.Count){"Selected policies ($($ids.Count)): "+($ids -join ', ')}else{'Selected policies (0): tick eligible policies below.'}}else{'Choose Custom to select individual policies. Audit all always scans the full catalogue.'}
 $window.FindName('ClearSelection').IsEnabled=$custom -and $ids.Count -gt 0
 $window.FindName('Preview').Content=if($custom){"Preview selected ($($ids.Count))"}else{'Preview changes'}
 $window.FindName('Check').Content=if($custom){"Check selected ($($ids.Count))"}else{'Check profile'}
 $window.FindName('Preview').IsEnabled=!$custom -or $ids.Count -gt 0
 $window.FindName('Check').IsEnabled=!$custom -or $ids.Count -gt 0
}
function Get-FriendlyPolicyName([string]$Id) {
 $names=@{
  RecallSnapshots='Recall screen snapshots'
  Recall='Windows Recall availability'
  ClickToDo='Click to Do suggestions'
  LegacyCopilot='Older Windows Copilot'
  StartWebSuggestions='Start menu web suggestions'
  EdgeSidebar='Edge sidebar'
  EdgeCompose='Edge writing assistance'
  EdgeAIHistory='Edge AI history search'
  EdgeAIAPIs='Edge built-in AI interfaces'
  AdvertisingId='Personalised advertising ID'
  TailoredExperiences='Personalised Windows experiences'
  Telemetry='Windows diagnostic data'
  ConsumerFeatures='Suggested consumer apps'
  CloudSearch='Cloud search results'
  ActivityPublishing='Publish activity history'
  ActivityUpload='Upload activity history'
  PaintCreator='Paint Image Creator'
  PaintCocreator='Paint Cocreator'
  NotepadAI='Notepad AI features'
  PaintGenerativeFill='Paint generative fill'
  SettingsAgent='AI settings assistant'
  EdgeCopilot='Edge Copilot policy'
  VoiceActivation='App voice activation'
  VoiceAboveLock='Voice activation on lock screen'
  ActivityFeed='Windows activity feed'
  OnlineSpeech='Online speech recognition'
  CrossDeviceClipboard='Clipboard across devices'
  AccountInfo='App access to account information'
 }
 if($names.ContainsKey($Id)){return $names[$Id]}
 return $Id
}
function Refresh-PolicyGrid {
 $filter=[string]$window.FindName('Search').Text
 $rows=@(foreach($p in $catalog){
 if($filter -and $p.Id.IndexOf($filter,[StringComparison]::OrdinalIgnoreCase) -lt 0 -and $p.Profile.IndexOf($filter,[StringComparison]::OrdinalIgnoreCase) -lt 0 -and (Get-FriendlyPolicyName $p.Id).IndexOf($filter,[StringComparison]::OrdinalIgnoreCase) -lt 0){continue}
 $status='Not configured'
 try{
 $key=Get-Item -LiteralPath $p.Path -ErrorAction Stop
 if($key.GetValueNames() -contains $p.Name){
 $status=if($key.GetValueKind($p.Name).ToString() -eq 'DWord' -and $key.GetValue($p.Name) -eq $p.Value){'Matches target'}else{'Different value'}
 }
 }catch [System.Management.Automation.ItemNotFoundException]{}catch{$status='Read failed'}
 [pscustomobject]@{Id=$p.Id;FriendlyName=(Get-FriendlyPolicyName $p.Id);Profile=$p.Profile;Review=$p.Review;Compatibility=$p.Compatibility;Evidence=if($script:localEvidence.ContainsKey($p.Id)){$script:localEvidence[$p.Id]}else{'Not inspected'};Status=$status;Chosen=$script:customIds.ContainsKey($p.Id);CanChoose=(!$p.Review -and [string]$window.FindName('Profile').SelectedItem.Content -eq 'Custom')}
 })
 $window.FindName('Policies').ItemsSource=$rows
 Update-CustomSummary
}
$window.FindName('Policies').AddHandler([Windows.Controls.Primitives.ButtonBase]::ClickEvent,[Windows.RoutedEventHandler]{
 param($sender,$eventArgs)
 $box=$eventArgs.OriginalSource
 if($box -isnot [Windows.Controls.CheckBox] -or !$box.Tag){return}
 if([string]$window.FindName('Profile').SelectedItem.Content -ne 'Custom'){return}
 $id=[string]$box.Tag
 if(!@($catalog|Where-Object {$_.Id -eq $id -and !$_.Review}).Count){return}
 if($box.IsChecked){$script:customIds[$id]=$true}else{$script:customIds.Remove($id)}
 if($box.DataContext -and $box.DataContext.Id -eq $id){$box.DataContext.Chosen=[bool]$box.IsChecked}
 Update-CustomSummary
})
$window.FindName('ClearSelection').Add_Click({$script:customIds.Clear();Refresh-PolicyGrid})
$window.FindName('Profile').Add_SelectionChanged({Refresh-PolicyGrid})
Refresh-PolicyGrid
$window.FindName('Search').Add_TextChanged({Refresh-PolicyGrid})
$window.FindName('Refresh').Add_Click({Refresh-PolicyGrid})
$script:resultHtml=$null
$window.FindName('OpenResult').Add_Click({
 if($script:resultHtml -and (Test-Path -LiteralPath $script:resultHtml -PathType Leaf)){Start-Process -FilePath $script:resultHtml}
})
$window.FindName('ResultPolicies').Add_SelectionChanged({
 $row=$window.FindName('ResultPolicies').SelectedItem
 $window.FindName('PolicyDetails').Text=if($row){@($row.Description,"Registry: $($row.Path)","Value name: $($row.Name)","Compatibility: $($row.Compatibility)","Reference: $($row.Source)") -join [Environment]::NewLine}else{'Select a policy to inspect its details.'}
})
function Show-StructuredResult($w,$output,$errors){
 $window.FindName('Components').ItemsSource=$null
 $window.FindName('ComponentSummary').Text='No component inventory for this operation.'
 $window.FindName('PolicyDetails').Text='Select a policy to inspect its details.'
 $window.FindName('ResultTitle').Text=if($w.Action -eq 'Audit'){'AI and privacy scan'}elseif($w.Action -eq 'PreviewPolicy'){'Policy change preview'}else{$w.Action}
 $window.FindName('ResultPolicies').ItemsSource=$null
 $window.FindName('ResultWarnings').Text=''
 $script:resultHtml=$null
 $window.FindName('OpenResult').IsEnabled=$false
 $window.FindName('ResultSummary').Text=if($w.ExitCode -eq 0){"Operation completed. See Diagnostics for detailed output."}else{"Operation failed (exit $($w.ExitCode)). See Diagnostics."}
 if($w.ExitCode -ne 0){return}
 if(!$w.ReportRoot){$window.FindName('ResultSummary').Text=(@($output,$errors) -join [Environment]::NewLine);return}
 if($w.Action -eq 'ListRestorePoints'){
 $files=@(Get-ChildItem -LiteralPath $w.ReportRoot -Filter restore-points.json -Recurse -File -ErrorAction SilentlyContinue)
 if($files.Count -ne 1){$window.FindName('ResultSummary').Text='No unique recovery inventory produced. See Diagnostics.';return}
 $points=@((Get-Content -LiteralPath $files[0].FullName -Raw | ConvertFrom-Json).Points)
 $window.FindName('ResultSummary').Text="$($points.Count) restore points found. See Discovered components for the inventory. Enumeration does not establish protection availability."
 $window.FindName('Components').ItemsSource=@(foreach($point in $points){[pscustomobject]@{Category='Restore point';Name="$($point.SequenceNumber) - $($point.Description)";Detail=$point.CreationTime}})
 $window.FindName('ComponentSummary').Text='Restore point inventory (read-only).'
 return
 }
 $files=@(Get-ChildItem -LiteralPath $w.ReportRoot -Filter audit.json -Recurse -File -ErrorAction SilentlyContinue)
 if($files.Count -ne 1){$window.FindName('ResultSummary').Text='No unique structured report was produced. See Diagnostics.';return}
 $a=Get-Content -LiteralPath $files[0].FullName -Raw | ConvertFrom-Json
 $rows=@($a.Policies)
 if($w.Action -eq 'Check'){$rows=@($rows|Where-Object Id -in @($a.SelectedPolicyIds))}
 $eligible=@($rows|Where-Object {!$_.Review})
 $matches=@($eligible|Where-Object Status -eq 'Policy configured (enforcement unverified)').Count
 $reviewCount=@($rows|Where-Object Review).Count
 $scope=if($w.Action -eq 'Audit'){'All policies'}else{$w.Profile}
 $window.FindName('ResultSummary').Text="$scope | $matches of $($eligible.Count) settings match suggested restrictions. $($eligible.Count-$matches) do not match. $reviewCount need manual review. These results do not prove which features are active."
 $window.FindName('ResultPolicies').ItemsSource=@(foreach($row in $rows){
 $current=if($row.Exists){ConvertTo-Json -InputObject $row.Value -Compress -Depth 8}else{'Not configured'}
 $outcome=if($row.Review){'Manual review only'}elseif($row.Status -eq 'Policy configured (enforcement unverified)'){'Matches target; no change needed'}elseif($w.Action -eq 'PreviewPolicy'){'Would set target DWORD; no change made'}else{'Differs from target'}
 $category=if($row.Review){'Review'}elseif($row.Status -eq 'Policy configured (enforcement unverified)'){'Match'}else{'Different'}
 $description=($row.Id -creplace '([a-z0-9])([A-Z])','$1 $2')
 if($row.Id -eq 'AdvertisingId'){$description='Candidate restriction on the Windows advertising identifier used for personalised advertising.'}
 [pscustomobject]@{Id=$row.Id;FriendlyName=(Get-FriendlyPolicyName $row.Id);Current=$current;Target=$row.Target;Outcome=$outcome;Name=$row.Name;Category=$category;Description=$description;Path=$row.Path;Compatibility=$row.Compatibility;Source=$row.Source}
 })
 if($w.Action -ne 'PreviewPolicy'){
 $components=@(
 foreach($item in $a.Apps){if($item){[pscustomobject]@{Category='Installed app';Name=$item.Name;Detail=$item.PackageFullName}}}
 foreach($item in $a.Provisioned){if($item){[pscustomobject]@{Category='Provisioned app';Name=$item.DisplayName;Detail=$item.PackageName}}}
 foreach($item in $a.Optional){if($item){[pscustomobject]@{Category='Optional feature';Name=$item.FeatureName;Detail=$item.State}}}
 foreach($item in $a.Tasks){if($item){[pscustomobject]@{Category='Scheduled task';Name=$item.TaskName;Detail="$($item.State) | $($item.TaskPath)"}}}
 )
 $window.FindName('Components').ItemsSource=$components
 $window.FindName('ComponentSummary').Text="$($components.Count) discovered entries. Detection is not proof of AI use; scan warnings may indicate incomplete coverage."
 }
 $window.FindName('ResultWarnings').Text=(@($a.Warnings) -join ' | ')
 $html=Join-Path $files[0].DirectoryName 'audit.html'
 if(Test-Path -LiteralPath $html -PathType Leaf){$script:resultHtml=$html;$window.FindName('OpenResult').IsEnabled=$true}
}
$script:worker=$null
$script:developmentTransaction=$null
$timer=New-Object Windows.Threading.DispatcherTimer
$timer.Interval=[TimeSpan]::FromMilliseconds(300)
$timer.Add_Tick({
 if(!$script:worker -or !$script:worker.Process.HasExited){return}
 $timer.Stop()
 $w=$script:worker
 try{
 $w.Process.WaitForExit()
 if($w.NativeRequest){
  if($w.Process.ExitCode -ne 0 -or (Get-Item -LiteralPath $w.Out).Length -gt 32768){
   $window.FindName('Results').Text=[string](Get-Content -LiteralPath $w.Err -Raw)
   throw 'No verified development result was received. Check for a development transaction before retrying.'
  }
  $result=Get-Content -LiteralPath $w.Out -Raw | ConvertFrom-Json
  Show-NativeOperationResult $result $w.NativeRequest
  if($result.Status -cin @('Applied','RollbackAvailable','Conflict','RecoveryRequired') -and $result.TransactionId){
   $script:developmentTransaction=$result.TransactionId
  }elseif($w.NativeRequest.Action -ceq 'RecoveryStatus' -or $result.Status -ceq 'RolledBack'){
   $script:developmentTransaction=$null
  }
  $window.FindName('Status').Text='Development operation finished. Review the verified result.'
  return
 }
 $w.Process.Refresh()
 # Start-Process may not retain a usable process handle after exit.
 $exitText=Get-Content -LiteralPath $w.ExitFile -Raw -ErrorAction SilentlyContinue
 $exitNumber=0
 if([int]::TryParse(([string]$exitText).Trim(),[ref]$exitNumber) -and $exitNumber -in @(0,1)){
 $w.ExitCode=$exitNumber
 }else{
 $nativeExit=$w.Process.ExitCode
 if($null -eq $nativeExit){throw 'Worker ended without a completion code. Inspect the report directory and Diagnostics.'}
 $w.ExitCode=$nativeExit
 }
 $output=Get-Content -LiteralPath $w.Out -Raw -ErrorAction SilentlyContinue
 $errors=Get-Content -LiteralPath $w.Err -Raw -ErrorAction SilentlyContinue
 $window.FindName('Results').Text=(@("Exit code: $($w.ExitCode)",$output,$errors) -join [Environment]::NewLine)
 $window.FindName('Status').Text="Operation finished (exit $($w.ExitCode)). Review results; registry match is not enforcement."
 Show-StructuredResult $w $output $errors
 Refresh-PolicyGrid
 }catch{
  if($w.NativeRequest){
   $script:developmentTransaction=$null
   $window.FindName('Status').Text='Development result unavailable.'
  }
  $window.FindName('ResultSummary').Text=$_.Exception.Message
 }finally{
 $w.Process.Dispose()
 $workerFiles=@($w.Out,$w.Err,$w.ExitFile,$w.InputFile)|Where-Object {$_}
 Remove-Item -LiteralPath $workerFiles -Force -ErrorAction SilentlyContinue
 $script:worker=$null
 $window.FindName('Progress').IsIndeterminate=$false
 $window.FindName('Tabs').IsEnabled=$true
 }
})
$window.Add_Closing({param($sender,$eventArgs) if($script:worker){$eventArgs.Cancel=$true}})

function Show-DesktopWorker([string]$Title){
 $window.FindName('Tabs').SelectedIndex=4
 $window.FindName('Tabs').IsEnabled=$false
 $window.FindName('Results').Text=''
 $window.FindName('ResultTitle').Text=$Title
 $window.FindName('ResultSummary').Text='Please wait.'
 $window.FindName('ResultWarnings').Text=''
 $window.FindName('ResultPolicies').ItemsSource=$null
 $window.FindName('OpenResult').IsEnabled=$false
 $window.FindName('Progress').IsIndeterminate=$true
 $window.FindName('Status').Text=$Title
 $timer.Start()
}

function Invoke-DesktopEngine {
 param(
  [ValidateSet('Audit','Check','PreviewPolicy','ProtectionStatus','ListRestorePoints','Backup','Restore','OpenSystemRestore','EnableMonitoring','DisableMonitoring')]
  [string]$Action,[string]$ProfileName='Recommended',[string[]]$Ids=@(),[string]$File
 )
 if($Action -eq 'Restore' -and !$File){throw 'Select a backup to preview.'}
 # Encode a fixed command with quoted literal arguments; never interpolate executable user input.
 $quote={param([string]$v) "'"+$v.Replace("'","''")+"'"}
 $reportRoot=$null
 if($Action -in @('Audit','Check','PreviewPolicy','Backup','ListRestorePoints')){
 $reportRoot=Join-Path $reports ("desktop-"+[guid]::NewGuid().ToString())
 }
 $command='& '+(& $quote $engine)+' -Action '+(& $quote $Action)+' -Profile '+(& $quote $ProfileName)
 if($reportRoot){$command+=' -OutputDirectory '+(& $quote $reportRoot)}
 if($Ids.Count){$command+=' -Feature @('+ (($Ids|ForEach-Object {& $quote $_}) -join ',')+')'}
 if($Action -eq 'Restore'){$command+=' -WhatIf -Backup '+(& $quote $File)}
 $exitFile=[IO.Path]::GetTempFileName()
 $exitLiteral=& $quote $exitFile
 $command='$ErrorActionPreference="Stop"; $ProgressPreference="SilentlyContinue"; try { '+$command+'; Set-Content -LiteralPath '+$exitLiteral+' -Value 0 -Encoding ASCII; exit 0 } catch { Set-Content -LiteralPath '+$exitLiteral+' -Value 1 -Encoding ASCII; Write-Error $_ -ErrorAction Continue; exit 1 }'
 $encoded=[Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($command))
 $out=[IO.Path]::GetTempFileName()
 $err=[IO.Path]::GetTempFileName()
 try {
 $process=Start-Process -FilePath $exe -ArgumentList @('-NoProfile','-NonInteractive','-OutputFormat','Text','-EncodedCommand',$encoded) -WindowStyle Hidden -RedirectStandardOutput $out -RedirectStandardError $err -PassThru
 $script:worker=@{Process=$process;Out=$out;Err=$err;ExitFile=$exitFile;Action=$Action;Profile=$ProfileName;ReportRoot=$reportRoot}
 Show-DesktopWorker "Running $Action..."
 }catch{Remove-Item -LiteralPath $out,$err,$exitFile -Force -ErrorAction SilentlyContinue;throw}
}
function Invoke-ProfileAction([ValidateSet('Check','PreviewPolicy')][string]$Action){
 $name=[string]$window.FindName('Profile').SelectedItem.Content
 $ids=@()
 if($name -eq 'Custom'){
 $ids=@($catalog|Where-Object {!$_.Review -and $script:customIds.ContainsKey($_.Id)}|ForEach-Object {$_.Id})
 if(!$ids.Count){throw 'Tick eligible policy checkboxes first.'}
 }
 Invoke-DesktopEngine -Action $Action -ProfileName $name -Ids $ids
}
function Select-RecoveryFile([string]$Name){
 $dialog=New-Object Microsoft.Win32.OpenFileDialog
 $dialog.Filter="JSON files (*.json)|*.json"
 $dialog.FileName=$Name
 if(Test-Path -LiteralPath $reports){$dialog.InitialDirectory=$reports}
 if($dialog.ShowDialog() -eq $true){return $dialog.FileName}
}
function Invoke-UiSafe([scriptblock]$Work){try{& $Work}catch{[Windows.MessageBox]::Show($_.Exception.Message,'Windows AI Control','OK','Error')|Out-Null}}
$window.FindName('Audit').Add_Click({Invoke-UiSafe {Invoke-DesktopEngine -Action Audit}})
$window.FindName('HomeScan').Add_Click({Invoke-UiSafe {Invoke-DesktopEngine -Action Audit}})
function Update-AdvancedMode {
 $visible=if($window.FindName('AdvancedMode').IsChecked){'Visible'}else{'Collapsed'}
 if($visible -eq 'Collapsed' -and $window.FindName('Tabs').SelectedIndex -in @(1,2,3,5)){$window.FindName('Tabs').SelectedIndex=0}
 foreach($name in @('AdvancedPolicies','AdvancedRecovery','AdvancedReports','AdvancedHealth')){$window.FindName($name).Visibility=$visible}
}
$window.FindName('AdvancedMode').Add_Checked({Update-AdvancedMode})
$window.FindName('AdvancedMode').Add_Unchecked({Update-AdvancedMode})
Update-AdvancedMode
$window.FindName('HomePolicies').Add_Click({$window.FindName('AdvancedMode').IsChecked=$true;$window.FindName('Tabs').SelectedIndex=1})
$window.FindName('HomeHealth').Add_Click({$window.FindName('AdvancedMode').IsChecked=$true;$window.FindName('Tabs').SelectedIndex=5})
$window.FindName('HomeReports').Add_Click({Invoke-UiSafe {if(!(Test-Path -LiteralPath $reports)){throw 'Run a scan first.'};Start-Process explorer.exe -ArgumentList ('"'+$reports+'"')}})
$window.FindName('Check').Add_Click({Invoke-UiSafe {Invoke-ProfileAction Check}})
$window.FindName('Preview').Add_Click({Invoke-UiSafe {Invoke-ProfileAction PreviewPolicy}})
$window.FindName('Protection').Add_Click({Invoke-UiSafe {Invoke-DesktopEngine -Action ProtectionStatus}})
$window.FindName('ListPoints').Add_Click({Invoke-UiSafe {Invoke-DesktopEngine -Action ListRestorePoints}})
$window.FindName('Backup').Add_Click({Invoke-UiSafe {Invoke-DesktopEngine -Action Backup}})
$window.FindName('Restore').Add_Click({Invoke-UiSafe {$file=Select-RecoveryFile 'backup.json';if($file){Invoke-DesktopEngine -Action Restore -File $file}}})
$window.FindName('SystemProtection').Add_Click({Invoke-UiSafe {Start-Process -FilePath (Join-Path $env:SystemRoot 'System32\SystemPropertiesProtection.exe')}})
$window.FindName('DeletePoint').IsEnabled=$false
$window.FindName('Apply').IsEnabled=$false
$window.FindName('ExecuteRestore').IsEnabled=$false
$window.FindName('CreatePoint').IsEnabled=$false
if(!$desktopAdmin){
 foreach($control in @('Protection','ListPoints','Backup','Restore','Wizard')){
 $window.FindName($control).IsEnabled=$false
 $window.FindName($control).ToolTip='Requires an administrator session; unavailable in standard-user preview.'
 }
 $window.Title='Windows AI Control | Standard-user beta (limited audit)'
}
$window.FindName('Wizard').Add_Click({Invoke-UiSafe {Invoke-DesktopEngine -Action OpenSystemRestore}})
$window.FindName('Reports').Add_Click({Invoke-UiSafe {if(!(Test-Path -LiteralPath $reports)){throw 'Run an audit first.'};Start-Process explorer.exe -ArgumentList ('"'+$reports+'"')}})
$window.FindName('ReportInventory').Add_Click({Invoke-UiSafe {
 $days=[int]$window.FindName('Retention').SelectedItem.Content
 $rows=@(& (Join-Path $PSScriptRoot 'scripts/Clean-Reports.ps1') -OlderThanDays $days -Preview)
 $kb=[math]::Round(($rows|Measure-Object Bytes -Sum).Sum/1KB,1)
 $window.FindName('ReportInventoryText').Text="Eligible folders: $($rows.Count); reclaimable: $kb KB"+[Environment]::NewLine+($rows|Format-Table Modified,Bytes,Path -AutoSize|Out-String -Width 220)
}})
$window.FindName('OfficeCompatibility').Add_Click({Invoke-UiSafe {
 $rows=@(& (Join-Path $PSScriptRoot 'scripts/Check-OfficeSignIn.ps1'))
 $window.FindName('ReportInventoryText').Text=($rows|Format-Table Scope,Version,Value,Status -AutoSize|Out-String -Width 180)+[Environment]::NewLine+'Read-only check. No authentication or licensing settings changed. Managed policies should be reviewed with your administrator.'
}})
$window.FindName('InspectAdmx').Add_Click({Invoke-UiSafe {
 $result=& (Join-Path $PSScriptRoot 'scripts/Inspect-Admx.ps1')
 $script:localEvidence=@{}
 foreach($row in $result.Policies){$script:localEvidence[$row.Id]=$row.Status}
 Refresh-PolicyGrid
 $window.FindName('ReportInventoryText').Text=($result.Policies|Format-Table Id,Status -AutoSize|Out-String -Width 160)+[Environment]::NewLine+($result.Warnings -join [Environment]::NewLine)
}})
$window.FindName('CleanReports').Add_Click({Invoke-UiSafe {
 if($desktopAdmin){throw 'Use the standard-user desktop for report cleanup.'}
 $cleaner=Join-Path $PSScriptRoot 'scripts/Clean-Reports.ps1'
 $days=[int]$window.FindName('Retention').SelectedItem.Content
 $candidates=@(& $cleaner -OlderThanDays $days -Preview)
 if(!$candidates.Count){[Windows.MessageBox]::Show('No eligible ordinary reports for the selected retention period. Recovery files are preserved.','Report cleanup')|Out-Null;return}
 $size=[math]::Round(($candidates|Measure-Object Bytes -Sum).Sum/1KB,1)
 $paths=($candidates|Select-Object -ExpandProperty Path) -join [Environment]::NewLine
 if([Windows.MessageBox]::Show("Permanently delete $($candidates.Count) ordinary report folders ($size KB)? Recovery files are excluded. Candidates will be rechecked before deletion.",'Confirm report cleanup','YesNo','Warning') -ne 'Yes'){return}
 $removed=@(& $cleaner -OlderThanDays $days -ApprovedPath @($candidates.Path) -Confirm:$false)
 [Windows.MessageBox]::Show("Removed $($removed.Count) report folders.",'Report cleanup')|Out-Null
}})
$window.FindName('EnableMonitor').Add_Click({Invoke-UiSafe {Invoke-DesktopEngine -Action EnableMonitoring}})
$window.FindName('DisableMonitor').Add_Click({Invoke-UiSafe {Invoke-DesktopEngine -Action DisableMonitoring}})
Import-Module (Join-Path $PSScriptRoot 'modules/CompatibilityBaseline.psm1') -Force
$script:compatibilityRows=@()
$script:compatibilityDiff=@()
$window.FindName('SaveCompatibility').Add_Click({Invoke-UiSafe {
 if(!$script:compatibilityRows.Count){throw 'Run compatibility checks first.'}
 $dialog=New-Object Microsoft.Win32.SaveFileDialog
 $dialog.Filter='JSON baseline (*.json)|*.json'
 $dialog.FileName='compatibility-baseline.json'
 if($dialog.ShowDialog() -ne $true){return}
 $baseline=New-CompatibilityBaseline -Rows $script:compatibilityRows
 $baseline|ConvertTo-Json -Depth 6|Set-Content -LiteralPath $dialog.FileName -Encoding UTF8
 $window.FindName('CompatibilitySummary').Text='Baseline saved. Contains computer name and user SID; redact before sharing.'
}})
$window.FindName('ExportCompatibilityDiff').Add_Click({Invoke-UiSafe {
 if(!$script:compatibilityDiff.Count){throw 'Compare a baseline first.'}
 $dialog=New-Object Microsoft.Win32.SaveFileDialog
 $dialog.Filter='CSV report (*.csv)|*.csv'
 $dialog.FileName='compatibility-comparison.csv'
 if($dialog.ShowDialog() -ne $true){return}
 $script:compatibilityDiff | Select-Object Area,Name,State,Detail | ForEach-Object {
 $row=$_
 $safe=[ordered]@{}
 foreach($field in @('Area','Name','State','Detail')){
 $v=[string]$row.$field
 if($v -match '^\s*[=+\-@]' -or $v -match '^[\t\r\n]'){$v="'"+$v}
 $safe[$field]=$v
 }
 [pscustomobject]$safe
 } | Export-Csv -LiteralPath $dialog.FileName -NoTypeInformation -Encoding UTF8
 $window.FindName('CompatibilitySummary').Text='Comparison exported. Review contents before sharing.'
}})
$window.FindName('CompareCompatibility').Add_Click({Invoke-UiSafe {
 $dialog=New-Object Microsoft.Win32.OpenFileDialog
 $dialog.Filter='JSON baseline (*.json)|*.json'
 if($dialog.ShowDialog() -ne $true){return}
 if((Get-Item -LiteralPath $dialog.FileName).Length -gt 2MB){throw 'Baseline exceeds size limit'}
 $baseline=Get-Content -LiteralPath $dialog.FileName -Raw|ConvertFrom-Json
 $script:compatibilityRows=@(& (Join-Path $PSScriptRoot 'scripts/Check-SystemCompatibility.ps1'))
 $diff=@(Compare-CompatibilityBaseline -Baseline $baseline -Rows $script:compatibilityRows)
 $script:compatibilityDiff=$diff
 $window.FindName('ExportCompatibilityDiff').IsEnabled=($diff.Count -gt 0)
 $window.FindName('CompatibilityGrid').ItemsSource=$diff
 $changed=@($diff|Where-Object State -ne 'Unchanged').Count
 $window.FindName('CompatibilitySummary').Text="$changed differences across $($diff.Count) observations. Differences are not proof of failure. No settings changed."
}})
$window.FindName('RunCompatibility').Add_Click({Invoke-UiSafe {
 $script:compatibilityDiff=@()
 $window.FindName('ExportCompatibilityDiff').IsEnabled=$false
 $rows=@(& (Join-Path $PSScriptRoot 'scripts/Check-SystemCompatibility.ps1'))
 $script:compatibilityRows=$rows
 $window.FindName('CompatibilityGrid').ItemsSource=$rows
 $review=@($rows|Where-Object {$_.State -match 'review|blocked|unavailable'}).Count
 $window.FindName('CompatibilitySummary').Text="$($rows.Count) observations; $review require review or are unavailable. No settings changed."
}})
function Show-NativeOperationResult($result,$request){
 $view=ConvertTo-ControlNativeResult -Result $result -Request $request
 $rows=@(foreach($row in $view.Rows){
  $policy=$catalog|Where-Object {$_.Id -ceq $row.PolicyId}|Select-Object -First 1
  [pscustomobject]@{
   FriendlyName=(Get-FriendlyPolicyName $row.PolicyId);Current=$row.Current;Target=$row.Target
   Outcome=$row.Outcome;Category=$row.Category;Name=$policy.Name;Path=$policy.Path
   Description=if($request.Action -ceq 'Preview'){'Machine-wide registry setting in the 64-bit view'}else{'Isolated development registry value'}
   Compatibility=$policy.Compatibility;Source=$policy.Source
  }
 })
 $script:resultHtml=$null
 $window.FindName('OpenResult').IsEnabled=$false
 $window.FindName('ResultTitle').Text=$view.Title
 $window.FindName('ResultSummary').Text=if($view.TransactionId){
  "$($view.Summary)`nTransaction $($view.TransactionId)"
 }else{$view.Summary}
 $window.FindName('ResultWarnings').Text=if($request.Action -ceq 'Preview'){
  'Registry configuration is not proof of enforcement.'
 }else{'This result covers the disposable development registry fixture.'}
 $window.FindName('ResultPolicies').ItemsSource=$rows
 $window.FindName('Components').ItemsSource=$null
 $window.FindName('ComponentSummary').Text='No component scan performed.'
 $window.FindName('Results').Text=($result|ConvertTo-Json -Depth 6)
 $window.FindName('Tabs').SelectedIndex=4
}
$window.FindName('NativePreview').Add_Click({Invoke-UiSafe {
 if($desktopAdmin){throw 'Use the standard-user desktop for native preview.'}
 if($script:worker){throw 'Wait for the current operation to finish.'}
 if([string]$window.FindName('Profile').SelectedItem.Content -ne 'Custom'){throw 'Choose Custom and select one to four supported policies.'}
 $ids=@($catalog|Where-Object {!$_.Review -and $script:customIds.ContainsKey($_.Id)}|ForEach-Object {$_.Id})
 $allowed=@('NotepadAI','PaintCreator','PaintCocreator','PaintGenerativeFill')
 if(!$ids.Count -or @($ids|Where-Object {$_ -cnotin $allowed}).Count){throw 'Select only Notepad AI or the three Paint AI policies.'}
 $request=New-ControlNativeRequest -Action Preview -PolicyId $ids
 $result=& (Join-Path $PSScriptRoot 'scripts/Preview-NativeTransaction.ps1') -PolicyId $request.PolicyIds
 Show-NativeOperationResult $result $request
}})
$nativeHelper=Join-Path $PSScriptRoot 'security\SecurityContract\bin\Release\net10.0-windows\SecurityContract.exe'
$packagedNative=Join-Path $PSScriptRoot 'native-preview\SecurityContract.exe'
if(Test-Path -LiteralPath $packagedNative -PathType Leaf){$nativeHelper=$packagedNative}
$window.FindName('NativePreview').IsEnabled=(!$desktopAdmin -and (Test-Path -LiteralPath $nativeHelper -PathType Leaf))

function Start-DevelopmentOperation($request){
 if(!$DevelopmentOperations -or $consumerInstalled -or $desktopAdmin -or $script:worker){
  throw 'The development operation is unavailable.'
 }
 $inputPath=[IO.Path]::GetTempFileName()
 $out=[IO.Path]::GetTempFileName()
 $err=[IO.Path]::GetTempFileName()
 try{
  $request|ConvertTo-Json -Compress|Set-Content -LiteralPath $inputPath -Encoding ASCII
  $process=Start-Process -FilePath $nativeHelper -ArgumentList '--development-request' -WindowStyle Hidden -RedirectStandardInput $inputPath -RedirectStandardOutput $out -RedirectStandardError $err -PassThru
  $null=$process.Handle
  $script:worker=@{Process=$process;Out=$out;Err=$err;InputFile=$inputPath;NativeRequest=$request}
  Show-DesktopWorker 'Waiting for development authorization and result…'
 }catch{Remove-Item -LiteralPath $inputPath,$out,$err -Force -ErrorAction SilentlyContinue;throw}
}
if($DevelopmentOperations){
 if(!(Test-Path -LiteralPath $nativeHelper -PathType Leaf)){throw 'Build the development client before opening this desktop.'}
 & $nativeHelper --development-ready
 if($LASTEXITCODE -ne 0){throw 'The protected development helper and limited UAC token are required.'}
 $window.FindName('Apply').Content='Apply to development fixture'
 $window.FindName('ExecuteRestore').Content='Roll back development transaction'
 $window.FindName('DevelopmentRecovery').Visibility='Visible'
 $window.FindName('Apply').IsEnabled=$true
 $window.FindName('ExecuteRestore').IsEnabled=$true
 $window.FindName('Apply').Add_Click({Invoke-UiSafe {
  if([string]$window.FindName('Profile').SelectedItem.Content -ne 'Custom'){throw 'Choose Custom and select the development policies.'}
  $ids=@($catalog|Where-Object {!$_.Review -and $script:customIds.ContainsKey($_.Id)}|ForEach-Object {$_.Id})
  Start-DevelopmentOperation (New-ControlNativeRequest -Action Apply -PolicyId $ids)
 }})
 $window.FindName('DevelopmentRecovery').Add_Click({Invoke-UiSafe {
  Start-DevelopmentOperation (New-ControlNativeRequest -Action RecoveryStatus)
 }})
 $window.FindName('ExecuteRestore').Add_Click({Invoke-UiSafe {
  if(!$script:developmentTransaction){throw 'Select Find development transaction before rolling back.'}
  Start-DevelopmentOperation (New-ControlNativeRequest -Action Rollback -TransactionId $script:developmentTransaction)
 }})
}

$window.FindName('NativeReadiness').Add_Click({Invoke-UiSafe {
 if($desktopAdmin){throw 'Use the standard-user desktop.'}
 if($script:worker){throw 'Wait for the current operation to finish.'}
 $report=& (Join-Path $PSScriptRoot 'scripts/Get-NativeReadiness.ps1')
 $lines=@('Apply and Rollback are blocked.')
 if($report.PSObject.Properties['Compatibility']){
  $lines+=@(foreach($item in $report.Compatibility){
   $reason=switch -CaseSensitive ($item.Status){
    'DocumentedMinimumsMet' {'Meets the documented minimums. Effective enforcement still needs verification.'}
    'EditionUnverified' {'This Windows edition has no verified support.'}
    'WindowsBuildUnsupported' {'This Windows build is below the documented minimum.'}
    'WindowsUpdateRequired' {'A supported Windows update level could not be verified.'}
    'ApplicationVersionUnavailable' {'The installed app version could not be verified.'}
    'PaintApplicabilityUnverified' {'Policy behavior for this Paint version still needs verification.'}
    'NotepadUpdateRequired' {'The installed Notepad version is below the documented minimum.'}
    default {'Compatibility is unknown.'}
   }
   "$(Get-FriendlyPolicyName $item.PolicyId) | $reason"
  })
 }
 $window.FindName('NativeReadinessText').Text=$lines -join [Environment]::NewLine
 $window.FindName('Results').Text=($report|ConvertTo-Json -Depth 6)
}})
$window.FindName('HeaderVersion').Text=if($DevelopmentOperations){"$version | Disposable development"}else{"$version | Consumer beta"}
$window.FindName('AboutVersion').Text="$version | GPL-3.0"
if($consumerInstalled){
 $window.FindName('NativeReadiness').Visibility='Collapsed'
 $window.FindName('NativeReadinessText').Visibility='Collapsed'
}
$window.FindName('NativeReadiness').IsEnabled=(!$consumerInstalled -and !$desktopAdmin -and (Test-Path -LiteralPath $nativeHelper -PathType Leaf))

$null=$window.ShowDialog()
