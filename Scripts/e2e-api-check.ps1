# End-to-end check of the HelpDesk API against a running copy (LocalDB on a developer machine).
#
# 1. Start the API:   dotnet run --project Helpdesk.API --launch-profile http
# 2. Run this file:   pwsh Scripts/e2e-api-check.ps1
#
# It signs in as the seeded admin, creates its own test users (new email addresses on every run)
# and walks through the whole ticket flow. Every line is PASS or FAIL; the exit code is the number of FAILs.
param(
    [string]$BaseUrl = 'http://localhost:5220',
    [string]$AdminEmail = 'admin@helpdesk.com',
    [string]$AdminPassword
)

$ErrorActionPreference = 'Stop'

if (-not $AdminPassword) {
    # The dev admin password lives in user-secrets, not in a file.
    $project = Join-Path $PSScriptRoot '..\Helpdesk.API\Helpdesk.API.csproj'
    $line = dotnet user-secrets list --project $project | Where-Object { $_ -like 'SeedAdmin:Password = *' }
    $AdminPassword = ($line -replace '^SeedAdmin:Password = ', '')
}

$script:passed = 0
$script:failed = 0

function Check([string]$name, [bool]$ok, [string]$detail = '') {
    if ($ok) { $script:passed++; Write-Output "PASS  $name" }
    else { $script:failed++; Write-Output "FAIL  $name  $detail" }
}

function Api([string]$method, [string]$path, [string]$token, $body) {
    $params = @{ Uri = "$BaseUrl$path"; Method = $method; SkipHttpErrorCheck = $true; UseBasicParsing = $true; Headers = @{} }
    if ($token) { $params.Headers.Authorization = "Bearer $token" }
    if ($null -ne $body) { $params.ContentType = 'application/json'; $params.Body = ($body | ConvertTo-Json) }
    $r = Invoke-WebRequest @params
    $raw = if ($r.Content -is [byte[]]) { [Text.Encoding]::UTF8.GetString($r.Content) } else { [string]$r.Content }
    $json = $null
    if ($raw) { try { $json = $raw | ConvertFrom-Json } catch { } }
    [pscustomobject]@{ Status = [int]$r.StatusCode; Body = $json; Raw = $raw; Type = ($r.Headers['Content-Type'] -join '') }
}

function Upload([string]$ticketId, [string]$token, [string]$fileName, [byte[]]$bytes) {
    $client = [System.Net.Http.HttpClient]::new()
    $client.DefaultRequestHeaders.Authorization = [System.Net.Http.Headers.AuthenticationHeaderValue]::new('Bearer', $token)
    $content = [System.Net.Http.MultipartFormDataContent]::new()
    $part = [System.Net.Http.ByteArrayContent]::new($bytes)
    $part.Headers.ContentType = [System.Net.Http.Headers.MediaTypeHeaderValue]::new('application/octet-stream')
    $content.Add($part, 'file', $fileName)
    $r = $client.PostAsync("$BaseUrl/api/ticket/$ticketId/attachments", $content).GetAwaiter().GetResult()
    $raw = $r.Content.ReadAsStringAsync().GetAwaiter().GetResult()
    $json = $null
    if ($raw) { try { $json = $raw | ConvertFrom-Json } catch { } }
    $client.Dispose()
    [pscustomobject]@{ Status = [int]$r.StatusCode; Body = $json; Raw = $raw }
}

function Login([string]$email, [string]$password) {
    Api POST '/api/auth/login' $null @{ email = $email; password = $password }
}

$run = Get-Date -Format 'MMddHHmmss'
$password = 'Test-Pass1'
$empA = "emp.a.$run@test.local"
$empB = "emp.b.$run@test.local"
$eng = "eng.$run@test.local"

Write-Output "== Sign-in and sign-up =="

$admin = Login $AdminEmail $AdminPassword
Check 'admin signs in with the seeded password' ($admin.Status -eq 200 -and $admin.Body.role -eq 'Admin') "status $($admin.Status)"
$adminToken = $admin.Body.token

Check 'old default password "password" is refused' ((Login $AdminEmail 'password').Status -eq 401)
Check 'roles list needs a sign-in' ((Api GET '/api/master/roles').Status -eq 401)

$departments = Api GET '/api/master/departments'
Check 'departments list is open for the sign-up form' ($departments.Status -eq 200 -and $departments.Body.Count -ge 1)
$departmentId = $departments.Body[0].id

$roles = (Api GET '/api/master/roles' $adminToken).Body
$adminRoleId = ($roles | Where-Object code -eq 'ADMIN').id
$engineerRoleId = ($roles | Where-Object code -eq 'SUPPORT_ENGINEER').id

$weak = Api POST '/api/auth/register' $null @{ firstName = 'Weak'; lastName = 'Pass'; email = "weak.$run@test.local"; password = 'abc'; departmentId = $departmentId }
Check 'weak password is refused with a clear message' ($weak.Status -eq 400 -and $weak.Raw -match 'Password must be') $weak.Raw

$reg = Api POST '/api/auth/register' $null @{ firstName = 'Asha'; lastName = 'Employee'; email = $empA; password = $password; departmentId = $departmentId; roleId = $adminRoleId }
Check 'employee A registers' ($reg.Status -eq 200) $reg.Raw
$a = Login $empA $password
Check 'sign-up that asks for the Admin role still becomes an Employee' ($a.Body.role -eq 'Employee') "role $($a.Body.role)"
$aToken = $a.Body.token

Check 'same email cannot register twice' ((Api POST '/api/auth/register' $null @{ firstName = 'Asha'; lastName = 'Again'; email = $empA; password = $password; departmentId = $departmentId }).Status -eq 409)
Check 'unknown department is refused' ((Api POST '/api/auth/register' $null @{ firstName = 'No'; lastName = 'Dept'; email = "nodept.$run@test.local"; password = $password; departmentId = [guid]::NewGuid() }).Status -eq 400)

(Api POST '/api/auth/register' $null @{ firstName = 'Bala'; lastName = 'Employee'; email = $empB; password = $password; departmentId = $departmentId }) | Out-Null
$b = Login $empB $password
$bToken = $b.Body.token

(Api POST '/api/auth/register' $null @{ firstName = 'Esha'; lastName = 'Engineer'; email = $eng; password = $password; departmentId = $departmentId }) | Out-Null
$e = Login $eng $password
$oldEngineerToken = $e.Body.token

Check 'employee cannot call an admin-only API' ((Api GET '/api/users' $aToken).Status -eq 403)

Write-Output "== Roles and deactivation =="

$roleChange = Api PUT "/api/users/$($e.Body.userId)/role" $adminToken @{ roleId = $engineerRoleId }
Check 'admin makes a user a Support Engineer' ($roleChange.Status -eq 200 -and $roleChange.Body.roleName -eq 'Support Engineer') $roleChange.Raw
Check 'token from before the role change stops working' ((Api GET '/api/ticket' $oldEngineerToken).Status -eq 401)
$e = Login $eng $password
Check 'engineer signs in again with the new role' ($e.Body.role -eq 'Support Engineer')
$eToken = $e.Body.token

Check 'admin deactivates employee B' ((Api DELETE "/api/users/$($b.Body.userId)" $adminToken).Status -eq 200)
Check 'deactivated user: existing token stops working' ((Api GET '/api/ticket' $bToken).Status -eq 401)
$blocked = Login $empB $password
Check 'deactivated user cannot sign in' ($blocked.Status -eq 403 -and $blocked.Body.detail -match 'deactivated') $blocked.Raw
$bDetail = (Api GET "/api/users/$($b.Body.userId)" $adminToken).Body
$reactivate = Api PUT "/api/users/$($b.Body.userId)" $adminToken @{ firstName = $bDetail.firstName; lastName = $bDetail.lastName; email = $bDetail.email; departmentId = $bDetail.departmentId; isActive = $true }
$b = Login $empB $password
Check 'reactivated user can sign in again' ($reactivate.Status -eq 200 -and $b.Status -eq 200)
$bToken = $b.Body.token

Write-Output "== Raise a ticket =="

$priorities = (Api GET '/api/master/ticket-priorities' $aToken).Body
$categories = (Api GET '/api/master/ticket-categories' $aToken).Body
$statuses = (Api GET '/api/master/ticket-statuses' $aToken).Body
$high = $priorities | Where-Object code -eq 'HIGH'
function StatusId([string]$code) { ($statuses | Where-Object code -eq $code).id }

$created = Api POST '/api/ticket' $aToken @{ title = "Laptop will not start $run"; description = 'Black screen after the update.'; priorityId = $high.id; categoryId = $categories[0].id }
$ticket = $created.Body
Check 'employee A raises a ticket (201)' ($created.Status -eq 201 -and $ticket.statusCode -eq 'OPEN') $created.Raw
Check 'ticket number looks like TKT-yyyyMMdd-0001' ($ticket.ticketNumber -match '^TKT-\d{8}-\d{4}$') $ticket.ticketNumber
$dueHours = ([datetime]$ticket.dueDate - [datetime]$ticket.createdAt).TotalHours
Check "due date is created + priority SLA hours ($($high.slaHours)h)" ([math]::Abs($dueHours - $high.slaHours) -lt 0.01) "got $dueHours h"
Check 'dates are sent as UTC (end with Z)' ($created.Raw -match '"createdAt":"[^"]+Z"')
$second = (Api POST '/api/ticket' $aToken @{ title = "Second ticket $run"; description = 'Mouse is not working.'; priorityId = $high.id; categoryId = $categories[0].id }).Body
Check 'second ticket gets a different number' ($second.ticketNumber -and $second.ticketNumber -ne $ticket.ticketNumber) "$($second.ticketNumber)"
$noTitle = Api POST '/api/ticket' $aToken @{ title = ''; description = 'x'; priorityId = $high.id; categoryId = $categories[0].id }
Check 'ticket without a title is refused (400)' ($noTitle.Status -eq 400)
Check 'ticket with an unknown priority is refused (400, not 500)' ((Api POST '/api/ticket' $aToken @{ title = 'Bad priority'; description = 'x'; priorityId = [guid]::NewGuid(); categoryId = $categories[0].id }).Status -eq 400)
Check 'page size above the limit is refused (400)' ((Api GET '/api/ticket?pageSize=5000' $aToken).Status -eq 400)
Check 'page number 0 is refused (400)' ((Api GET '/api/ticket?pageNumber=0' $aToken).Status -eq 400)

$id = $ticket.id

Write-Output "== Who can see a ticket =="

Check 'owner opens the ticket' ((Api GET "/api/ticket/$id" $aToken).Status -eq 200)
$other = Api GET "/api/ticket/$id" $bToken
Check 'another employee gets 404 for the ticket' ($other.Status -eq 404)
Check 'errors use problem details with a detail message' ($other.Type -match 'application/problem\+json' -and $other.Body.detail -eq 'Ticket not found.') "$($other.Type) $($other.Raw)"
Check 'another employee cannot read its comments' ((Api GET "/api/ticket/$id/comments" $bToken).Status -eq 404)
Check 'another employee cannot comment on it' ((Api POST "/api/ticket/$id/comments" $bToken @{ body = 'I should not be here'; isInternal = $false }).Status -eq 404)
Check 'another employee cannot read its history' ((Api GET "/api/ticket/$id/history" $bToken).Status -eq 404)
Check 'another employee cannot list its files' ((Api GET "/api/ticket/$id/attachments" $bToken).Status -eq 404)
$pdfBytes = [Text.Encoding]::ASCII.GetBytes("%PDF-1.4 e2e test file $run")
Check 'another employee cannot upload a file to it' ((Upload $id $bToken 'evil.pdf' $pdfBytes).Status -eq 404)
Check 'employee B sees none of A''s tickets in the list' (((Api GET '/api/ticket?pageSize=100' $bToken).Body.items | Where-Object id -eq $id).Count -eq 0)
Check 'engineer sees the unassigned ticket in the list' (((Api GET '/api/ticket?pageSize=100&unassigned=true' $eToken).Body.items | Where-Object id -eq $id).Count -eq 1)
$unauth = Api GET "/api/ticket/$id"
Check 'no sign-in gives 401 as problem details' ($unauth.Status -eq 401 -and $unauth.Type -match 'application/problem\+json') "$($unauth.Type)"

Write-Output "== Comments and files =="

$comment = Api POST "/api/ticket/$id/comments" $aToken @{ body = 'It also beeps three times.'; isInternal = $false }
Check 'owner adds a comment and gets JSON back' ($comment.Status -eq 200 -and $comment.Body.id -and $comment.Body.authorName -eq 'Asha Employee') "$($comment.Type) $($comment.Raw)"
Check 'employee cannot add an internal note' ((Api POST "/api/ticket/$id/comments" $aToken @{ body = 'secret'; isInternal = $true }).Status -eq 403)

$upload = Upload $id $aToken 'error-screen.pdf' $pdfBytes
Check 'owner uploads a PDF and gets JSON back' ($upload.Status -eq 200 -and $upload.Body.fileName -eq 'error-screen.pdf' -and -not $upload.Raw.Contains('filePath')) $upload.Raw
Check 'a .exe upload is refused' ((Upload $id $aToken 'tool.exe' $pdfBytes).Status -eq 400)
$fileId = $upload.Body.id
$download = Invoke-WebRequest "$BaseUrl/api/ticket/$id/attachments/$fileId/download" -Headers @{ Authorization = "Bearer $aToken" } -SkipHttpErrorCheck -UseBasicParsing
Check 'owner downloads the file through the API' ($download.StatusCode -eq 200 -and $download.RawContentLength -eq $pdfBytes.Length) "status $($download.StatusCode)"
Check 'another employee cannot download it' ((Api GET "/api/ticket/$id/attachments/$fileId/download" $bToken).Status -eq 404)
$storedFolder = Join-Path $PSScriptRoot '..\Helpdesk.API\App_Data\uploads\tickets'
$storedFile = Get-ChildItem $storedFolder -ErrorAction SilentlyContinue | Sort-Object LastWriteTime | Select-Object -Last 1
Check 'the file is stored outside wwwroot (App_Data)' ($null -ne $storedFile)
if ($storedFile) {
    Check 'the stored file cannot be fetched as a static file' ((Api GET "/uploads/tickets/$($storedFile.Name)").Status -eq 404)
}

Write-Output "== Assign =="

Check 'employee cannot assign a ticket' ((Api PUT "/api/ticket/$id/assign" $aToken @{ assignedToUserId = $e.Body.userId }).Status -eq 403)
Check 'engineer cannot change the status of a ticket that is not theirs' ((Api PUT "/api/ticket/$id/status" $eToken @{ statusId = (StatusId 'IN_PROGRESS') }).Status -eq 403)
Check 'a ticket cannot be assigned to an employee' ((Api PUT "/api/ticket/$id/assign" $adminToken @{ assignedToUserId = $b.Body.userId }).Status -eq 400)
$assignees = (Api GET '/api/ticket/assignees' $adminToken).Body
Check 'assignee list contains the engineer' (($assignees | Where-Object id -eq $e.Body.userId).Count -eq 1)
$assigned = Api PUT "/api/ticket/$id/assign" $adminToken @{ assignedToUserId = $e.Body.userId }
Check 'admin assigns the ticket and gets JSON back' ($assigned.Status -eq 200 -and $assigned.Body.statusCode -eq 'ASSIGNED' -and $assigned.Body.assigneeName -eq 'Esha Engineer') "$($assigned.Type) $($assigned.Raw)"
$taken = Api PUT "/api/ticket/$($second.id)/assign" $eToken @{ assignedToUserId = $e.Body.userId }
Check 'engineer takes an unassigned ticket for themselves' ($taken.Status -eq 200 -and $taken.Body.assignedToUserId -eq $e.Body.userId) $taken.Raw

Write-Output "== Status flow =="

$forEngineer = (Api GET "/api/ticket/$id" $eToken).Body
Check 'engineer is offered only "In Progress" next' (($forEngineer.allowedNextStatuses.code -join ',') -eq 'IN_PROGRESS') ($forEngineer.allowedNextStatuses.code -join ',')
Check 'employee is offered no status changes' ((Api GET "/api/ticket/$id" $aToken).Body.allowedNextStatuses.Count -eq 0)
Check 'employee cannot change the status' ((Api PUT "/api/ticket/$id/status" $aToken @{ statusId = (StatusId 'IN_PROGRESS') }).Status -eq 403)
$skip = Api PUT "/api/ticket/$id/status" $eToken @{ statusId = (StatusId 'RESOLVED') }
Check 'skipping from Assigned to Resolved is refused' ($skip.Status -eq 400 -and $skip.Body.detail -match 'cannot move') $skip.Raw
$inProgress = Api PUT "/api/ticket/$id/status" $eToken @{ statusId = (StatusId 'IN_PROGRESS') }
Check 'engineer moves it to In Progress (JSON reply)' ($inProgress.Status -eq 200 -and $inProgress.Body.statusCode -eq 'IN_PROGRESS') $inProgress.Raw
$note = Api POST "/api/ticket/$id/comments" $eToken @{ body = 'Internal: needs a new battery.'; isInternal = $true }
Check 'engineer adds an internal note' ($note.Status -eq 200 -and $note.Body.isInternal -eq $true)
$resolved = Api PUT "/api/ticket/$id/status" $eToken @{ statusId = (StatusId 'RESOLVED') }
Check 'engineer moves it to Resolved' ($resolved.Status -eq 200 -and $resolved.Body.statusCode -eq 'RESOLVED' -and $resolved.Body.resolvedOn) $resolved.Raw
$reopened = Api PUT "/api/ticket/$id/status" $eToken @{ statusId = (StatusId 'IN_PROGRESS') }
Check 'a Resolved ticket can be reopened' ($reopened.Status -eq 200 -and -not $reopened.Body.resolvedOn) $reopened.Raw
(Api PUT "/api/ticket/$id/status" $eToken @{ statusId = (StatusId 'RESOLVED') }) | Out-Null
$closed = Api PUT "/api/ticket/$id/status" $eToken @{ statusId = (StatusId 'CLOSED') }
Check 'engineer closes the ticket' ($closed.Status -eq 200 -and $closed.Body.statusCode -eq 'CLOSED' -and $closed.Body.allowedNextStatuses.Count -eq 0) $closed.Raw
Check 'a Closed ticket cannot change status' ((Api PUT "/api/ticket/$id/status" $adminToken @{ statusId = (StatusId 'IN_PROGRESS') }).Status -eq 400)
Check 'a Closed ticket takes no more comments' ((Api POST "/api/ticket/$id/comments" $aToken @{ body = 'Thanks'; isInternal = $false }).Status -eq 400)

Write-Output "== What the employee sees =="

$mine = (Api GET "/api/ticket/$id" $aToken).Body
Check 'employee sees the final status and the engineer' ($mine.statusCode -eq 'CLOSED' -and $mine.assigneeName -eq 'Esha Engineer')
$ownerComments = (Api GET "/api/ticket/$id/comments" $aToken).Body
Check 'employee sees comments but not the internal note' (@($ownerComments).Count -eq 1 -and -not ($ownerComments | Where-Object isInternal))
Check 'engineer sees the internal note' (@((Api GET "/api/ticket/$id/comments" $eToken).Body | Where-Object isInternal).Count -eq 1)
$history = @((Api GET "/api/ticket/$id/history" $aToken).Body)
$actions = $history.action -join ' | '
Check 'history lists every step' ($actions -eq 'Ticket Created | Comment Added | Attachment Uploaded | Ticket Assigned | Status Changed | Status Changed | Status Changed | Status Changed | Status Changed') $actions
Check 'history says who did each step' (($history | Where-Object action -eq 'Ticket Assigned').userName -eq 'System Administrator' -and ($history | Where-Object action -eq 'Ticket Created').userName -eq 'Asha Employee')
Check 'employee history hides the internal note' (-not ($history | Where-Object action -eq 'Internal Note Added'))
Check 'engineer history shows the internal note' (@((Api GET "/api/ticket/$id/history" $eToken).Body | Where-Object action -eq 'Internal Note Added').Count -eq 1)

Write-Output "== Dashboard figures follow the same visibility =="

$aStats = (Api GET '/api/dashboard/stats' $aToken).Body
$adminStats = (Api GET '/api/dashboard/stats' $adminToken).Body
Check 'employee dashboard counts only their own tickets' ($aStats.totalTickets -eq 2) "total $($aStats.totalTickets)"
Check 'admin dashboard counts all tickets' ($adminStats.totalTickets -ge 2)
Check 'employee B dashboard shows no tickets' ((Api GET '/api/dashboard/stats' $bToken).Body.totalTickets -eq 0)
$activity = @((Api GET '/api/dashboard/activity' $aToken).Body)
Check 'employee activity feed has no internal notes' ($activity.Count -ge 1 -and -not ($activity | Where-Object activityType -eq 'Internal Note Added'))
Check 'SLA pages are for staff only' ((Api GET '/api/sla/performance' $aToken).Status -eq 403 -and (Api GET '/api/sla/performance' $eToken).Status -eq 200)

Write-Output "== Settings, colours and SLA state come from the server =="

$settings = Api GET '/api/settings/client'
Check 'upload rules are served from configuration (no sign-in needed)' ($settings.Status -eq 200 -and $settings.Body.uploads.maxFileSizeMb -gt 0 -and $settings.Body.uploads.allowedExtensions -contains '.pdf') $settings.Raw
Check 'password rule is served from configuration' ($settings.Body.passwordPolicy.description -match 'Password must be')
Check 'ticket carries the status and priority colours from master data' ($mine.statusColor -match '^#' -and $mine.priorityColor -eq $high.color) "$($mine.statusColor) $($mine.priorityColor)"
Check 'finished ticket carries its SLA result' ($mine.slaStatus -in @('Met', 'Breached')) $mine.slaStatus
Check 'open ticket carries its SLA state' ((Api GET "/api/ticket/$($second.id)" $aToken).Body.slaStatus -eq 'OnTrack')

Write-Output "== Admin: users =="

$newUserEmail = "nila.$run@test.local"
$newUser = Api POST '/api/users' $adminToken @{ firstName = 'Nila'; lastName = 'Engineer'; email = $newUserEmail; password = $password; roleId = $engineerRoleId; departmentId = $departmentId }
Check 'admin creates a user and chooses the role' ($newUser.Status -eq 200 -and $newUser.Body.roleName -eq 'Support Engineer') $newUser.Raw
Check 'the new user can sign in' ((Login $newUserEmail $password).Body.role -eq 'Support Engineer')
Check 'employee cannot create users' ((Api POST '/api/users' $aToken @{ firstName = 'No'; lastName = 'Way'; email = "no.$run@test.local"; password = $password; roleId = $adminRoleId; departmentId = $departmentId }).Status -eq 403)
Check 'admin cannot deactivate their own account' ((Api DELETE "/api/users/$($admin.Body.userId)" $adminToken).Status -eq 400)
Check 'admin cannot change their own role' ((Api PUT "/api/users/$($admin.Body.userId)/role" $adminToken @{ roleId = $engineerRoleId }).Status -eq 400)
Check 'last sign-in time is recorded' ($null -ne (Api GET "/api/users/$($admin.Body.userId)" $adminToken).Body.lastLoginAt)

Write-Output "== Admin: master data (everything added here shows up without a code change) =="

$category = Api POST '/api/master/ticket-categories' $adminToken @{ name = "Printer $run"; description = 'Printers and scanners' }
Check 'admin adds a category' ($category.Status -eq 200 -and $category.Body.id) $category.Raw
Check 'the new category is in the dropdown list at once' (@((Api GET '/api/master/ticket-categories' $aToken).Body | Where-Object id -eq $category.Body.id).Count -eq 1)
Check 'a second category with the same name is refused' ((Api POST '/api/master/ticket-categories' $adminToken @{ name = "Printer $run" }).Status -eq 409)
$renamed = Api PUT "/api/master/ticket-categories/$($category.Body.id)" $adminToken @{ name = "Printers $run"; description = 'Printers and scanners' }
Check 'admin renames the category' ($renamed.Body.name -eq "Printers $run") $renamed.Raw
$printerTicket = Api POST '/api/ticket' $aToken @{ title = "Printer jam $run"; description = 'Paper is stuck.'; priorityId = $high.id; categoryId = $category.Body.id }
Check 'a ticket can use the new category' ($printerTicket.Status -eq 201 -and $printerTicket.Body.categoryName -eq "Printers $run")
Check 'admin deletes the category' ((Api DELETE "/api/master/ticket-categories/$($category.Body.id)" $adminToken).Status -eq 200)
Check 'the deleted category is gone from the dropdown list' (@((Api GET '/api/master/ticket-categories' $aToken).Body | Where-Object id -eq $category.Body.id).Count -eq 0)
Check 'the old ticket still shows the deleted category name' ((Api GET "/api/ticket/$($printerTicket.Body.id)" $aToken).Body.categoryName -eq "Printers $run")
Check 'a new ticket cannot use the deleted category' ((Api POST '/api/ticket' $aToken @{ title = 'Uses a deleted category'; description = 'x'; priorityId = $high.id; categoryId = $category.Body.id }).Status -eq 400)
Check 'employee cannot add master data' ((Api POST '/api/master/ticket-categories' $aToken @{ name = "Nope $run" }).Status -eq 403)
Check 'employee cannot ask for the admin view' ((Api GET '/api/master/ticket-categories?all=true' $aToken).Status -eq 403)

$priority = Api POST '/api/master/ticket-priorities' $adminToken @{ name = "Urgent $run"; color = '#aa00ff'; slaHours = 2; sortOrder = 9 }
Check 'admin adds a priority with its own colour and SLA hours' ($priority.Status -eq 200 -and $priority.Body.code) $priority.Raw
$urgent = Api POST '/api/ticket' $aToken @{ title = "Server room is hot $run"; description = 'The air conditioning failed.'; priorityId = $priority.Body.id; categoryId = $categories[0].id }
$urgentHours = ([datetime]$urgent.Body.dueDate - [datetime]$urgent.Body.createdAt).TotalHours
Check 'a ticket with the new priority gets its SLA hours and colour' ([math]::Abs($urgentHours - 2) -lt 0.01 -and $urgent.Body.priorityColor -eq '#aa00ff') "hours $urgentHours colour $($urgent.Body.priorityColor)"
Check 'a colour that is not a hex code is refused' ((Api POST '/api/master/ticket-priorities' $adminToken @{ name = "Bad $run"; color = 'purple'; slaHours = 2; sortOrder = 9 }).Status -eq 400)

$status = Api POST '/api/master/ticket-statuses' $adminToken @{ name = "Waiting for user $run"; color = '#795548'; sequence = 3; isClosed = $false }
Check 'admin adds a status' ($status.Status -eq 200 -and $status.Body.code) $status.Raw
(Api PUT "/api/ticket/$($urgent.Body.id)/assign" $adminToken @{ assignedToUserId = $e.Body.userId }) | Out-Null
$nextSteps = (Api GET "/api/ticket/$($urgent.Body.id)" $eToken).Body.allowedNextStatuses
Check 'the new status is offered as a next step' (@($nextSteps | Where-Object id -eq $status.Body.id).Count -eq 1)
$waiting = Api PUT "/api/ticket/$($urgent.Body.id)/status" $eToken @{ statusId = $status.Body.id }
Check 'a ticket can move to the new status and shows its colour' ($waiting.Status -eq 200 -and $waiting.Body.statusName -eq "Waiting for user $run" -and $waiting.Body.statusColor -eq '#795548') $waiting.Raw
Check 'a status that tickets are in cannot be deleted' ((Api DELETE "/api/master/ticket-statuses/$($status.Body.id)" $adminToken).Status -eq 400)
Check 'a built-in status cannot be deleted' ((Api DELETE "/api/master/ticket-statuses/$(StatusId 'OPEN')" $adminToken).Status -eq 400)
(Api PUT "/api/ticket/$($urgent.Body.id)/status" $eToken @{ statusId = (StatusId 'IN_PROGRESS') }) | Out-Null
Check 'the status can be deleted once no ticket is in it' ((Api DELETE "/api/master/ticket-statuses/$($status.Body.id)" $adminToken).Status -eq 200)
Check 'admin deletes the priority; the ticket keeps showing it' ((Api DELETE "/api/master/ticket-priorities/$($priority.Body.id)" $adminToken).Status -eq 200 -and (Api GET "/api/ticket/$($urgent.Body.id)" $aToken).Body.priorityName -eq "Urgent $run")

$department = Api POST '/api/master/departments' $adminToken @{ name = "Legal $run"; description = 'Legal team'; isActive = $true }
Check 'admin adds a department' ($department.Status -eq 200) $department.Raw
Check 'the new department is on the sign-up list at once' (@((Api GET '/api/master/departments').Body | Where-Object id -eq $department.Body.id).Count -eq 1)
Check 'admin deletes the unused department' ((Api DELETE "/api/master/departments/$($department.Body.id)" $adminToken).Status -eq 200)
Check 'a department with active users cannot be deleted' ((Api DELETE "/api/master/departments/$departmentId" $adminToken).Status -eq 400)

$role = Api POST '/api/master/roles' $adminToken @{ name = "Auditor $run"; isActive = $true }
Check 'admin adds a role' ($role.Status -eq 200 -and $role.Body.code) $role.Raw
Check 'a built-in role cannot be renamed' ((Api PUT "/api/master/roles/$adminRoleId" $adminToken @{ name = 'Boss'; isActive = $true }).Status -eq 400)
Check 'a built-in role cannot be deleted' ((Api DELETE "/api/master/roles/$adminRoleId" $adminToken).Status -eq 400)
Check 'admin deletes the unused role' ((Api DELETE "/api/master/roles/$($role.Body.id)" $adminToken).Status -eq 200)
$adminRoles = (Api GET '/api/master/roles?all=true' $adminToken).Body
Check 'admin view of roles has user counts and marks the built-in roles' (($adminRoles | Where-Object code -eq 'ADMIN').isSystem -eq $true -and ($adminRoles | Where-Object code -eq 'EMPLOYEE').userCount -ge 1)

Write-Output "== Audit log =="

$audit = Api GET '/api/auditlogs?pageSize=5' $adminToken
Check 'audit log lists ticket actions with the ticket number' ($audit.Status -eq 200 -and $audit.Body.items[0].entityLabel -match '^TKT-') $audit.Raw
Check 'audit log is for admins only' ((Api GET '/api/auditlogs' $eToken).Status -eq 403)

Write-Output ""
Write-Output "RESULT: $script:passed passed, $script:failed failed"
exit $script:failed
