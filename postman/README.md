# Fayed API - Postman Collection

## 📁 Files

| File | Description |
|------|-------------|
| `fayed-api-collection.json` | Postman Collection with all 93 endpoints |
| `fayed-api-environment.json` | Postman Environment (variables) |

## 🚀 How to Use

### 1. Import into Postman
- Open Postman → **File** → **Import**
- Select both JSON files
- Or drag & drop them into Postman

### 2. Select Environment
- In the top-right dropdown, select **Fayed API (Local Development)**

### 3. Configure Base URL
- The default `base_url` is `https://localhost:7282`
- Change it in the environment if your API runs on a different port/URL

### 4. Authentication Flow
The collection is organized by business flow. Start from the top:

1. **🔐 Authentication → Register Factory**
   - Fill in the form-data with actual files (commercial registry, tax card, etc.)
   - After registration, confirm email via the link sent to your email

2. **🔐 Authentication → Login**
   - The **test script** automatically captures the JWT token
   - Once captured, `{{token}}` is set for all subsequent requests

3. Proceed through the flow:
   - 📂 Categories → Browse listings by category
   - ✅ Verification → KYB document processing
   - 👤 Profile → View/update your profile
   - 📦 Listings → Create and manage products
   - 💬 Offers / 🛒 Purchase Offers → Negotiate deals
   - 📋 Orders → Track orders
   - 📄 Contracts → Generate/sign contracts
   - 💳 Payments → Pay down payment
   - 💬 Chat → Communicate with trading partner
   - ⚖️ Disputes → Raise/resolve issues
   - ⚙️ Admin Panel → Admin management

### 5. Token Auto-Capture
- **Login** and **Register** endpoints save `token` to collection variables
- All protected endpoints use `Authorization: Bearer {{token}}`
- If the token expires, just call **Login** again

### 6. Variables to Set Manually
Some endpoints need IDs that come from previous responses:

| Variable | Comes from | Used in |
|----------|-----------|---------|
| `{{listingId}}` | Create Listing response | Offers, Orders, Chat |
| `{{orderId}}` | Orders / Offers response | Contracts, Payments, Disputes |
| `{{chatId}}` | Create Chat response | Chat messages |
| `{{disputeId}}` | Create Dispute response | Dispute details |
| `{{caseId}}` | Pending KYB response | KYB details, decision |
| `{{factoryId}}` | Profile / Factory | Documents |
| `{{categoryId}}` | Categories | Categories CRUD |

Set them manually in the **Collection Variables** tab (right-click collection → **Edit** → **Variables**).

### 7. Admin Endpoints
Admin endpoints require logging in with an account that has the **Admin** role:
- Create an admin account manually in the database, or
- Use the admin seeding in `ContextSeed.cs`

### 8. File Upload Endpoints
These endpoints use `multipart/form-data`:
- 🔐 Register Factory (4 required files)
- ✅ Extract KYB (optional files)
- 👤 Update Profile (optional files)
- 📦 Create/Update Listing (images)
- 📎 Upload Document (file + type)

For file uploads, click "Select Files" in Postman's form-data editor.

## 🔄 End-to-End Test Scenario

For a complete flow test:

```
1.  Register Factory → (check email for confirmation link)
2.  Confirm Email
3.  Login                          → token captured ✓
4.  Get Categories
5.  Create Listing                 → note {{listingId}}
6.  Publish Listing
7.  Submit Offer (as another user) → note {{orderId}}
8.  Accept Offer
9.  Get Contract Form
10. Submit Contract
11. Accept Contract
12. Get Payment Summary
13. Pay                            → get paymentUrl
14. Simulated Callback             → confirms payment
15. Chat with trading partner
16. Complete Order
```
