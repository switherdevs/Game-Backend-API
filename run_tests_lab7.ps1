$baseUrl = "http://localhost:5254"
$results = @()

function Record-Test($id, $desc, $passed, $details) {
    $script:results += [PSCustomObject]@{
        ID = $id
        Description = $desc
        Passed = $passed
        Details = $details
    }
    $status = if ($passed) { "PASS" } else { "FAIL" }
    Write-Host "[$status] ${id}: $desc - $details"
}

# TC-A01: GET /api/classes (Public, 3 classes with correct stats)
try {
    $res = Invoke-RestMethod -Uri "$baseUrl/api/classes" -Method Get
    $pass = ($res.Count -eq 3) -and ($res[0].name -eq "Warrior") -and ($res[0].baseHp -eq 150) -and ($res[1].name -eq "Mage") -and ($res[1].baseHp -eq 90) -and ($res[2].name -eq "Archer") -and ($res[2].baseHp -eq 110)
    Record-Test "TC-A01" "Xem cac lop nhan vat (GET /api/classes)" $pass "Count: $($res.Count), W: $($res[0].baseHp), M: $($res[1].baseHp), A: $($res[2].baseHp)"
} catch {
    Record-Test "TC-A01" "Xem cac lop nhan vat (GET /api/classes)" $false $_.Exception.Message
}

# TC-A02: GET /api/topup-packages (Public, 4 packages sorted by price asc)
try {
    $res = Invoke-RestMethod -Uri "$baseUrl/api/topup-packages" -Method Get
    $pass = ($res.Count -eq 4) -and ($res[0].price -eq 20000) -and ($res[0].totalXu -eq 200) -and ($res[1].totalXu -eq 525) -and ($res[2].totalXu -eq 1100) -and ($res[3].totalXu -eq 2300)
    Record-Test "TC-A02" "Xem cac goi nap (GET /api/topup-packages)" $pass "Count: $($res.Count), G1: $($res[0].totalXu), G4: $($res[3].totalXu)"
} catch {
    Record-Test "TC-A02" "Xem cac goi nap (GET /api/topup-packages)" $false $_.Exception.Message
}

# TC-A03: POST /api/auth/register (Register Player A)
$userA = "player_a_" + (Get-Random -Minimum 1000 -Maximum 9999)
$passA = "Pass@123456"
$tokenA = ""
$codeA = ""
try {
    $body = @{ username = $userA; password = $passA } | ConvertTo-Json
    $res = Invoke-RestMethod -Uri "$baseUrl/api/auth/register" -Method Post -Body $body -ContentType "application/json"
    $codeA = $res.accountCode
    $pass = ($res.username -eq $userA) -and ($codeA -match "^GA[A-Z0-9]{6}$")
    Record-Test "TC-A03" "Dang ky tai khoan Player A (POST /api/auth/register)" $pass "Code: $codeA"
} catch {
    Record-Test "TC-A03" "Dang ky tai khoan Player A (POST /api/auth/register)" $false $_.Exception.Message
}

# TC-A04: POST /api/auth/login (Login A -> role Player, Login Admin -> role Admin)
$tokenAdmin = ""
try {
    $bodyA = @{ username = $userA; password = $passA } | ConvertTo-Json
    $resA = Invoke-RestMethod -Uri "$baseUrl/api/auth/login" -Method Post -Body $bodyA -ContentType "application/json"
    $tokenA = $resA.token
    
    $bodyAdmin = @{ username = "admin"; password = "Admin@123" } | ConvertTo-Json
    $resAdmin = Invoke-RestMethod -Uri "$baseUrl/api/auth/login" -Method Post -Body $bodyAdmin -ContentType "application/json"
    $tokenAdmin = $resAdmin.token

    $pass = ($resA.role -eq "Player") -and ($resAdmin.role -eq "Admin") -and ($tokenA.Length -gt 20) -and ($tokenAdmin.Length -gt 20)
    Record-Test "TC-A04" "Dang nhap tra role tuong ung (Player & Admin)" $pass "Role A: $($resA.role), Role Admin: $($resAdmin.role)"
} catch {
    Record-Test "TC-A04" "Dang nhap tra role tuong ung (Player & Admin)" $false $_.Exception.Message
}

$headersA = @{ Authorization = "Bearer $tokenA" }
$headersAdmin = @{ Authorization = "Bearer $tokenAdmin" }

# TC-A05: GET /api/accounts/me (Player A profile)
try {
    $res = Invoke-RestMethod -Uri "$baseUrl/api/accounts/me" -Method Get -Headers $headersA
    $pass = ($res.username -eq $userA) -and ($res.role -eq "Player") -and ($res.accountCode -eq $codeA) -and ($res.balance -eq 0)
    Record-Test "TC-A05" "Xem thong tin tai khoan cua minh (GET /api/accounts/me)" $pass "User: $($res.username), Balance: $($res.balance), Code: $($res.accountCode)"
} catch {
    Record-Test "TC-A05" "Xem thong tin tai khoan cua minh (GET /api/accounts/me)" $false $_.Exception.Message
}

# TC-A06: PUT /api/accounts/me/password (Doi mat khau)
$newPassA = "NewPass@123"
try {
    $body = @{ currentPassword = $passA; newPassword = $newPassA } | ConvertTo-Json
    $res = Invoke-WebRequest -Uri "$baseUrl/api/accounts/me/password" -Method Put -Headers $headersA -Body $body -ContentType "application/json" -UseBasicParsing
    $pass = ($res.StatusCode -eq 204)
    # Re-login with new password
    $loginNew = Invoke-RestMethod -Uri "$baseUrl/api/auth/login" -Method Post -Body (@{ username = $userA; password = $newPassA } | ConvertTo-Json) -ContentType "application/json"
    $tokenA = $loginNew.token
    $headersA = @{ Authorization = "Bearer $tokenA" }
    Record-Test "TC-A06" "Doi mat khau va dang nhap bang mat khau moi" ($pass -and ($loginNew.token.Length -gt 20)) "Status: $($res.StatusCode)"
} catch {
    Record-Test "TC-A06" "Doi mat khau va dang nhap bang mat khau moi" $false $_.Exception.Message
}

# TC-A07: POST /api/characters (Create Mage classId = 2)
$charMageId = 0
try {
    $body = @{ name = "MageHero"; classId = 2 } | ConvertTo-Json
    $res = Invoke-RestMethod -Uri "$baseUrl/api/characters" -Method Post -Headers $headersA -Body $body -ContentType "application/json"
    $charMageId = $res.id
    $pass = ($res.className -eq "Mage") -and ($res.level -eq 1) -and ($res.hp -eq 90) -and ($res.attack -eq 18) -and ($res.defense -eq 4)
    Record-Test "TC-A07" "Tao nhan vat Mage cap 1 chi so chuan (POST /api/characters)" $pass "ID: $charMageId, HP: $($res.hp), Atk: $($res.attack), Def: $($res.defense)"
} catch {
    Record-Test "TC-A07" "Tao nhan vat Mage cap 1 chi so chuan (POST /api/characters)" $false $_.Exception.Message
}

# TC-A08: POST /api/characters/{id}/level-up (Mage level up to 2)
try {
    $res = Invoke-RestMethod -Uri "$baseUrl/api/characters/$charMageId/level-up" -Method Post -Headers $headersA
    $pass = ($res.level -eq 2) -and ($res.hp -eq 100) -and ($res.attack -eq 23) -and ($res.defense -eq 5)
    Record-Test "TC-A08" "Thang cap Mage len cap 2 chi so tang dung" $pass "Lvl: $($res.level), HP: $($res.hp), Atk: $($res.attack), Def: $($res.defense)"
} catch {
    Record-Test "TC-A08" "Thang cap Mage len cap 2 chi so tang dung" $false $_.Exception.Message
}

# TC-A09: POST /api/characters (Create Warrior classId = 1)
$charWarId = 0
try {
    $body = @{ name = "WarHero"; classId = 1 } | ConvertTo-Json
    $res = Invoke-RestMethod -Uri "$baseUrl/api/characters" -Method Post -Headers $headersA -Body $body -ContentType "application/json"
    $charWarId = $res.id
    $pass = ($res.className -eq "Warrior") -and ($res.level -eq 1) -and ($res.hp -eq 150) -and ($res.attack -eq 12) -and ($res.defense -eq 10)
    Record-Test "TC-A09" "Tao nhan vat Warrior cap 1 chi so chuan" $pass "ID: $charWarId, HP: $($res.hp), Atk: $($res.attack), Def: $($res.defense)"
} catch {
    Record-Test "TC-A09" "Tao nhan vat Warrior cap 1 chi so chuan" $false $_.Exception.Message
}

# TC-A10: PUT /api/characters/{id} (Rename character)
try {
    $body = @{ name = "WarHeroRenamed" } | ConvertTo-Json
    $res = Invoke-RestMethod -Uri "$baseUrl/api/characters/$charWarId" -Method Put -Headers $headersA -Body $body -ContentType "application/json"
    $pass = ($res.name -eq "WarHeroRenamed")
    Record-Test "TC-A10" "Doi ten nhan vat (PUT /api/characters/{id})" $pass "Name: $($res.name)"
} catch {
    Record-Test "TC-A10" "Doi ten nhan vat (PUT /api/characters/{id})" $false $_.Exception.Message
}

# TC-A11: DELETE /api/characters/{id} (Player delete own character)
try {
    $delRes = Invoke-WebRequest -Uri "$baseUrl/api/characters/$charWarId" -Method Delete -Headers $headersA -UseBasicParsing
    $passDel = ($delRes.StatusCode -eq 204)
    # Check 404
    $pass404 = $false
    try {
        $getAfter = Invoke-RestMethod -Uri "$baseUrl/api/characters/$charWarId" -Method Get -Headers $headersA
    } catch {
        $statusCode = $_.Exception.Response.StatusCode.value__
        $pass404 = ($statusCode -eq 404)
    }
    Record-Test "TC-A11" "Nguoi choi xoa nhan vat cua minh (DELETE)" ($passDel -and $pass404) "Delete status: 204, GetAfter status: 404"
} catch {
    Record-Test "TC-A11" "Nguoi choi xoa nhan vat cua minh (DELETE)" $false $_.Exception.Message
}

# TC-A12: POST /api/topups (Create order package 1: 20,000 VND / 200 Xu)
$orderId1 = 0
try {
    $body = @{ packageId = 1 } | ConvertTo-Json
    $res = Invoke-RestMethod -Uri "$baseUrl/api/topups" -Method Post -Headers $headersA -Body $body -ContentType "application/json"
    $orderId1 = $res.id
    $pass = ($res.packageId -eq 1) -and ($res.amount -eq 20000) -and ($res.xuReceived -eq 200) -and ($res.status -eq "Pending") -and ($res.transferContent -eq $codeA)
    Record-Test "TC-A12" "Tao don nap tien Pending (POST /api/topups)" $pass "OrderID: $orderId1, Status: $($res.status), Transfer: $($res.transferContent)"
} catch {
    Record-Test "TC-A12" "Tao don nap tien Pending (POST /api/topups)" $false $_.Exception.Message
}

# TC-A13: POST /api/topups (Attempt duplicate pending order -> 409)
try {
    $body = @{ packageId = 2 } | ConvertTo-Json
    $res = Invoke-RestMethod -Uri "$baseUrl/api/topups" -Method Post -Headers $headersA -Body $body -ContentType "application/json"
    Record-Test "TC-A13" "Chan tao don nap thu hai khi dang co don Pending (409)" $false "Should have returned 409 but succeeded"
} catch {
    $statusCode = $_.Exception.Response.StatusCode.value__
    $pass = ($statusCode -eq 409)
    Record-Test "TC-A13" "Chan tao don nap thu hai khi dang co don Pending (409)" $pass "StatusCode: $statusCode"
}

# TC-A14: PUT /api/topups/{id}/cancel (Cancel pending order)
try {
    $res = Invoke-RestMethod -Uri "$baseUrl/api/topups/$orderId1/cancel" -Method Put -Headers $headersA
    $pass = ($res.status -eq "Cancelled")
    Record-Test "TC-A14" "Huy don nap dang Pending thanh Cancelled (PUT /api/topups/{id}/cancel)" $pass "Status: $($res.status)"
} catch {
    Record-Test "TC-A14" "Huy don nap dang Pending thanh Cancelled (PUT /api/topups/{id}/cancel)" $false $_.Exception.Message
}

# TC-A15_Prep: Create new order for Admin approval test (Package 2: 50,000 VND / 525 Xu)
$orderId2 = 0
try {
    $body = @{ packageId = 2 } | ConvertTo-Json
    $res = Invoke-RestMethod -Uri "$baseUrl/api/topups" -Method Post -Headers $headersA -Body $body -ContentType "application/json"
    $orderId2 = $res.id
    $pass = ($res.status -eq "Pending") -and ($res.xuReceived -eq 525)
    Record-Test "TC-A15_Prep" "Tao don nap goi 2 (525 Xu) de Admin xu ly" $pass "OrderID: $orderId2"
} catch {
    Record-Test "TC-A15_Prep" "Tao don nap goi 2 (525 Xu) de Admin xu ly" $false $_.Exception.Message
}

# TC-A15: PUT /api/admin/topups/{id}/approve (Admin approves order, balance +525 atomic)
try {
    $res = Invoke-RestMethod -Uri "$baseUrl/api/admin/topups/$orderId2/approve" -Method Put -Headers $headersAdmin
    $orderApproved = ($res.status -eq "Approved")
    
    # Check player balance updated to 525
    $profileA = Invoke-RestMethod -Uri "$baseUrl/api/accounts/me" -Method Get -Headers $headersA
    $balanceCorrect = ($profileA.balance -eq 525)

    Record-Test "TC-A15" "Admin duyet don nap nguyen tu va cong so du dung (PUT approve)" ($orderApproved -and $balanceCorrect) "Status: $($res.status), New Balance: $($profileA.balance)"
} catch {
    Record-Test "TC-A15" "Admin duyet don nap nguyen tu va cong so du dung (PUT approve)" $false $_.Exception.Message
}

# TC-A16: PUT /api/admin/topups/{id}/approve again -> 409 Conflict
try {
    $res = Invoke-RestMethod -Uri "$baseUrl/api/admin/topups/$orderId2/approve" -Method Put -Headers $headersAdmin
    Record-Test "TC-A16" "Chan duyet don da duyet (409 Conflict)" $false "Should have failed with 409"
} catch {
    $statusCode = $_.Exception.Response.StatusCode.value__
    $pass = ($statusCode -eq 409)
    Record-Test "TC-A16" "Chan duyet don da duyet (409 Conflict)" $pass "StatusCode: $statusCode"
}

# TC-A17: Create order 3 & Admin reject test
$orderId3 = 0
try {
    $body = @{ packageId = 1 } | ConvertTo-Json
    $resOrder = Invoke-RestMethod -Uri "$baseUrl/api/topups" -Method Post -Headers $headersA -Body $body -ContentType "application/json"
    $orderId3 = $resOrder.id

    $bodyReject = @{ note = "Sai noi dung chuyen khoan" } | ConvertTo-Json
    $resReject = Invoke-RestMethod -Uri "$baseUrl/api/admin/topups/$orderId3/reject" -Method Put -Headers $headersAdmin -Body $bodyReject -ContentType "application/json"
    $passReject = ($resReject.status -eq "Rejected") -and ($resReject.note -eq "Sai noi dung chuyen khoan")

    # Verify balance did NOT change (still 525)
    $profileA = Invoke-RestMethod -Uri "$baseUrl/api/accounts/me" -Method Get -Headers $headersA
    $passBalance = ($profileA.balance -eq 525)

    Record-Test "TC-A17" "Admin tu choi don nap voi ly do va khong cong Xu" ($passReject -and $passBalance) "Status: $($resReject.status), Note: $($resReject.note), Balance: $($profileA.balance)"
} catch {
    Record-Test "TC-A17" "Admin tu choi don nap voi ly do va khong cong Xu" $false $_.Exception.Message
}

# TC-A18: GET /api/admin/accounts (Admin xem danh sach tai khoan)
try {
    $res = Invoke-RestMethod -Uri "$baseUrl/api/admin/accounts" -Method Get -Headers $headersAdmin
    $pass = ($res.Count -ge 16) -and ($res[0].accountCode.Length -eq 8)
    Record-Test "TC-A18" "Admin xem danh sach tai khoan (GET /api/admin/accounts)" $pass "Count: $($res.Count)"
} catch {
    Record-Test "TC-A18" "Admin xem danh sach tai khoan (GET /api/admin/accounts)" $false $_.Exception.Message
}

# TC-A19: GET /api/admin/characters (Admin xem danh sach toan bo nhan vat kem owner)
try {
    $res = Invoke-RestMethod -Uri "$baseUrl/api/admin/characters" -Method Get -Headers $headersAdmin
    $pass = ($res.Count -ge 7) -and ($res[0].ownerUsername.Length -gt 0)
    Record-Test "TC-A19" "Admin xem danh sach toan bo nhan vat (GET /api/admin/characters)" $pass "Count: $($res.Count), First owner: $($res[0].ownerUsername)"
} catch {
    Record-Test "TC-A19" "Admin xem danh sach toan bo nhan vat (GET /api/admin/characters)" $false $_.Exception.Message
}

# TC-A20: DELETE /api/admin/characters/{id} (Admin xoa nhan vat cua bat ky ai)
try {
    # Admin deletes $charMageId created by Player A
    $res = Invoke-WebRequest -Uri "$baseUrl/api/admin/characters/$charMageId" -Method Delete -Headers $headersAdmin -UseBasicParsing
    $pass = ($res.StatusCode -eq 204)
    Record-Test "TC-A20" "Admin xoa nhan vat cua nguoi khac thanh cong (DELETE)" $pass "Status: $($res.StatusCode)"
} catch {
    Record-Test "TC-A20" "Admin xoa nhan vat cua nguoi khac thanh cong (DELETE)" $false $_.Exception.Message
}

# TC-A21: 401 Unauthorized check (Call protected endpoint without token)
try {
    $res = Invoke-RestMethod -Uri "$baseUrl/api/accounts/me" -Method Get
    Record-Test "TC-A21" "Chua dang nhap goi API co bao ve phai tra ve 401" $false "Should have returned 401"
} catch {
    $statusCode = $_.Exception.Response.StatusCode.value__
    $pass = ($statusCode -eq 401)
    Record-Test "TC-A21" "Chua dang nhap goi API co bao ve phai tra ve 401" $pass "StatusCode: $statusCode"
}

# TC-A22: 403 Forbidden check (Player calls Admin API)
try {
    $res = Invoke-RestMethod -Uri "$baseUrl/api/admin/accounts" -Method Get -Headers $headersA
    Record-Test "TC-A22" "Tai khoan Player goi API Admin phai tra ve 403 Forbidden" $false "Should have returned 403"
} catch {
    $statusCode = $_.Exception.Response.StatusCode.value__
    $pass = ($statusCode -eq 403)
    Record-Test "TC-A22" "Tai khoan Player goi API Admin phai tra ve 403 Forbidden" $pass "StatusCode: $statusCode"
}

Write-Host "`n================ TEST SUMMARY ================"
$passedCount = ($results | Where-Object { $_.Passed }).Count
$totalCount = $results.Count
Write-Host "Passed: $passedCount / $totalCount tests."
