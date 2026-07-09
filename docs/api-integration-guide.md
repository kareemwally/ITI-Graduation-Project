# دليل تكامل الواجهة الأمامية — منصة فايد
## Frontend Integration & API Directory Guide

> **النسخة:** 1.0  
> **آخر تحديث:** يوليو 2026  
> **الهدف:** هذا المستند هو العقد التقني الرسمي بين فريق الباك إند وفريق الفرونت إند. يشرح كل endpoint في النظام وكيفية استخدامه من الواجهة الأمامية.

---

## 📋 هيكل الاستجابة الموحّد (BaseResponse)

جميع الـ endpoints ترجع البيانات مغلّفة داخل الكائن التالي:

```json
{
  "statusCode": 200,
  "isSuccess": true,
  "message": "رسالة توضيحية بالعربية",
  "data": { /* الباي لود الخاص بكل endpoint */ },
  "errors": null
}
```

| الحقل | النوع | الشرح |
|-------|-------|-------|
| `statusCode` | `int` | كود حالة HTTP (200, 201, 400, 404, 500) |
| `isSuccess` | `bool` | `true` عند النجاح، `false` عند الفشل |
| `message` | `string` | رسالة وصفيّة بالعربية |
| `data` | `T` | الباي لود الفعلي (يختلف حسب endpoint) |
| `errors` | `List<string>?` | قائمة الأخطاء (في حالة الفشل) |

**مهم:** في حالة `isSuccess = false`، اعرض `message` للمستخدم ويمكنك إظهار `errors` كتفاصيل إضافية.

---

## 🔐 المصادقة والتفويض (Authentication & Authorization)

### BASE URL: `/api/auth`

---

#### 1.1 تسجيل مصنع جديد — `POST /api/auth/register-factory`

**شرح العمل:**  
يقوم المستخدم بإنشاء حساب مصنع جديد على المنصة. يتم رفع 4 ملفات إجبارية (السجل التجاري، البطاقة الضريبية، الرقم القومي، صورة شخصية مع البطاقة). بعد التسجيل الناجح، يتم إرسال بريد إلكتروني لتأكيد الحساب قبل السماح بتسجيل الدخول.

**المصادقة:** ❌ — عام (AllowAnonymous)  
**الصلاحية:** لا تتطلب صلاحية محددة

**Request Payload:** `multipart/form-data`

| الحقل | النوع | إجباري | التحقق |
|-------|-------|--------|--------|
| `email` | `string` | ✅ | صيغة بريد صحيحة |
| `password` | `string` | ✅ | 8+ أحرف، رقم، حرف كبير، حرف صغير، رمز خاص |
| `name` | `string` | ✅ | اسم صاحب المصنع |
| `nationalId` | `string` | ✅ | الرقم القومي |
| `factoryName` | `string` | ✅ | الاسم القانوني للمصنع |
| `address` | `string` | ✅ | عنوان المصنع |
| `sector` | `string` | ✅ | قطاع النشاط (بلاستيك، معادن، إلخ) |
| `commercialRegistryNo` | `string` | ✅ | رقم السجل التجاري |
| `taxCardNo` | `string` | ✅ | رقم البطاقة الضريبية |
| `commercialRegistryFile` | `file` | ✅ | ملف السجل التجاري (PNG/JPG/PDF ≤5MB) |
| `taxCardFile` | `file` | ✅ | ملف البطاقة الضريبية (PNG/JPG/PDF ≤5MB) |
| `nationalIdFile` | `file` | ✅ | ملف الرقم القومي (PNG/JPG/PDF ≤5MB) |
| `selfieWithIdFile` | `file` | ✅ | صورة شخصية مع البطاقة (PNG/JPG/PDF ≤5MB) |
| `extractedFields` | `string` | ❌ | الحقول المستخرجة من AI (JSON string) |
| `recommendation` | `string` | ❌ | توصية AI (`Approve`, `Review`, `Reject`) |
| `modelVersion` | `string` | ❌ | نسخة الموديل المستخدم |

**Success Response (201 Created):**

```json
{
  "statusCode": 201,
  "isSuccess": true,
  "message": "تم تسجيل المصنع بنجاح. يرجى التحقق من بريدك الإلكتروني لتأكيد الحساب.",
  "data": {
    "userId": 42,
    "token": "eyJhbGciOiJI...",
    "email": "factory@example.com",
    "expiresAt": "2026-07-07T14:30:00Z"
  }
}
```

**Frontend UI Instructions:**

1. أنشئ نموذج تسجيل متعدد الخطوات (Multi-step form) لجمع البيانات الشخصية وبيانات المصنع والملفات
2. استخدم `multipart/form-data` مع `FormData` في JavaScript
3. أظهر شريط تقدم أثناء رفع الملفات (قد يستغرق 3-10 ثوانٍ حسب حجم الملفات)
4. **عند النجاح:** أظهر رسالة "تم التسجيل بنجاح، يرجى التحقق من بريدك الإلكتروني" واحفظ الـ token في `localStorage`
5. **عند الفشل:** اعرض رسالة الخطأ `message` أسفل الحقل المُشكل
6. **التنقل بعد النجاح:** وجّه المستخدم إلى `/confirm-email` مع عرض البريد الإلكتروني المسجل

---

#### 1.2 تأكيد البريد الإلكتروني — `GET /api/auth/confirm-email`

**شرح العمل:**  
يتم استدعاء هذا الـ endpoint عبر الرابط المرسل في البريد الإلكتروني لتأكيد حساب المستخدم. ينقر المستخدم على الرابط في بريده الإلكتروني.

**المصادقة:** ❌ — عام (AllowAnonymous)

**Query Parameters:**

| المعامل | النوع | إجباري | الشرح |
|---------|-------|--------|-------|
| `userId` | `string` | ✅ | معرّف المستخدم (مرسَل في رابط البريد) |
| `token` | `string` | ✅ | رمز التأكيد (مرسَل في رابط البريد) |

**Success Response (200 OK):**

```json
{
  "statusCode": 200,
  "isSuccess": true,
  "message": "تم تأكيد البريد الإلكتروني بنجاح. يمكنك الآن تسجيل الدخول.",
  "data": "Email confirmed successfully"
}
```

**Frontend UI Instructions:**

1. أنشئ صفحة `/confirm-email` تستقبل `userId` و `token` من Query String
2. عند تحميل الصفحة، استدعِ الـ endpoint فوراً مع إظهار spinner
3. **عند النجاح:** اعرض رسالة خضراء مع زر "تسجيل الدخول"
4. **عند الفشل:** اعرض رسالة حمراء مع تعليمات لإعادة إرسال رابط التأكيد
5. **التنقل بعد النجاح:** زر "تسجيل الدخول" ← `/login`

---

#### 1.3 تسجيل الدخول — `POST /api/auth/login`

**شرح العمل:**  
يسجّل المستخدم دخوله باستخدام البريد الإلكتروني وكلمة المرور. يجب أن يكون البريد الإلكتروني مؤكداً مسبقاً.

**المصادقة:** ❌ — عام (AllowAnonymous)

**Request Payload:**

```json
{
  "email": "factory@example.com",
  "password": "P@ssw0rd!"
}
```

**Success Response (200 OK):**

```json
{
  "statusCode": 200,
  "isSuccess": true,
  "message": "تم تسجيل الدخول بنجاح.",
  "data": {
    "userId": 42,
    "token": "eyJhbGciOiJI...",
    "email": "factory@example.com",
    "expiresAt": "2026-07-07T14:30:00Z"
  }
}
```

**Frontend UI Instructions:**

1. أنشئ صفحة تسجيل دخول بسيطة (حقلين: بريد إلكتروني + كلمة مرور)
2. عند الضغط على "تسجيل الدخول"، أظهر زر تحميل (loading state)
3. **عند النجاح:** احفظ `data.token` في `localStorage` أو `sessionStorage`
4. أضف الـ token تلقائياً إلى جميع الطلبات اللاحقة كهيدر `Authorization: Bearer {token}`
5. **عند الفشل (401):** اعرض رسالة "البريد الإلكتروني أو كلمة المرور غير صحيحة"
6. **عند الفشل (البريد غير مؤكد):** اعرض رسالة "يرجى تأكيد بريدك الإلكتروني أولاً" مع زر "إعادة إرسال رابط التأكيد"
7. **التنقل بعد النجاح:** وجّه المستخدم إلى `/dashboard` أو الصفحة الرئيسية

---

#### 1.4 نسيت كلمة المرور — `POST /api/auth/forgot-password`

**شرح العمل:**  
يرسل رابط إعادة تعيين كلمة المرور إلى البريد الإلكتروني للمستخدم.

**المصادقة:** ❌ — عام (AllowAnonymous)

**Request Payload:**

```json
{
  "email": "factory@example.com"
}
```

**Success Response (200 OK):**

```json
{
  "statusCode": 200,
  "isSuccess": true,
  "message": "تم إرسال رابط إعادة تعيين كلمة المرور إلى بريدك الإلكتروني."
}
```

**Frontend UI Instructions:**

1. أنشئ صفحة بسيطة بحقل بريد إلكتروني وزر "إرسال"
2. **عند النجاح:** اعرض رسالة "تم الإرسال" مع رابط للعودة إلى تسجيل الدخول
3. **عند الفشل:** إذا لم يكن البريد مسجلاً، لا تفضح ذلك لأسباب أمنية — اعرض نفس رسالة النجاح

---

#### 1.5 إعادة تعيين كلمة المرور — `POST /api/auth/reset-password`

**شرح العمل:**  
يقوم المستخدم بتعيين كلمة مرور جديدة باستخدام الرمز المرسل عبر البريد الإلكتروني.

**المصادقة:** ❌ — عام (AllowAnonymous)

**Request Payload:**

```json
{
  "email": "factory@example.com",
  "token": "CfDJ8H6...",
  "newPassword": "NewP@ssw0rd!",
  "confirmPassword": "NewP@ssw0rd!"
}
```

**Success Response (200 OK):**

```json
{
  "statusCode": 200,
  "isSuccess": true,
  "message": "تم إعادة تعيين كلمة المرور بنجاح. يمكنك الآن تسجيل الدخول بكلمة المرور الجديدة."
}
```

**Frontend UI Instructions:**

1. أنشئ صفحة `/reset-password` تستقبل `token` من Query String
2. أظهر نموذجاً بـ 3 حقول: بريد إلكتروني (مقروء فقط)، كلمة مرور جديدة، تأكيد كلمة المرور
3. **عند النجاح:** اعرض رسالة نجاح مع زر "تسجيل الدخول"
4. **عند الفشل (رمز غير صالح):** اعرض "رابط إعادة التعيين غير صالح أو منتهي الصلاحية"
5. **التنقل:** زر "تسجيل الدخول" ← `/login`

---

## 👤 الملف الشخصي (Profile)

### BASE URL: `/api/profile`
### المصادقة: ✅ — جميع الـ endpoints تتطلب Bearer Token

---

#### 2.1 عرض الملف الشخصي — `GET /api/profile`

**شرح العمل:**  
يعرض معلومات المستخدم والمصنع المسجّل دخوله حالياً.

**المصادقة:** ✅ Bearer Token  
**الصلاحية:** أي مستخدم مسجّل

**Success Response (200 OK):**

```json
{
  "statusCode": 200,
  "isSuccess": true,
  "message": "تم جلب الملف الشخصي.",
  "data": {
    "userId": 42,
    "name": "أحمد المصنع",
    "email": "factory@example.com",
    "phoneNumber": "01001234567",
    "nationalId": "12345678901234",
    "isEmailConfirmed": true,
    "factory": {
      "factoryId": 10,
      "legalName": "مصنع الأمل للبلاستيك",
      "address": "المنطقة الصناعية، العاشر من رمضان",
      "sector": "بلاستيك",
      "commercialRegistryNo": "CR-2024-12345",
      "taxCardNo": "TC-2024-67890",
      "logoUrl": "https://res.cloudinary.com/...",
      "verificationStatus": "Verified",
      "isSuspended": false
    }
  }
}
```

**Frontend UI Instructions:**

1. استدعِ هذا الـ endpoint عند تحميل صفحة البروفايل (مثلاً `/profile`)
2. **حالة التحميل:** اعرض Skeleton loader
3. **عند النجاح:** املأ الحقول في النموذج
4. **حالة التحقق (verificationStatus):**
   - `Pending`: اعرض شعار أصفر "قيد المراجعة" مع نص توضيحي
   - `Verified`: اعرض شعار أخضر "موثّق" مع أيقونة علامة صح
   - `Rejected`: اعرض شعار أحمر مع سبب الرفض
5. **إذا كان الحساب معلّقاً (`isSuspended: true`):** اعرض رسالة حمراء "حسابك معلّق" وعدم السماح بأي إجراءات
6. **خطأ 401:** وجّه المستخدم إلى صفحة تسجيل الدخول

---

#### 2.2 تحديث الملف الشخصي — `PUT /api/profile`

**شرح العمل:**  
يقوم المستخدم بتحديث بيانات ملفه الشخصي. يمكن رفع ملف جديد (مثلاً شعار المصنع).

**المصادقة:** ✅ Bearer Token

**Request Payload:** `multipart/form-data`

| الحقل | النوع | إجباري |
|-------|-------|--------|
| `name` | `string` | ❌ |
| `phoneNumber` | `string` | ❌ |
| `factoryName` | `string` | ❌ |
| `address` | `string` | ❌ |
| `sector` | `string` | ❌ |
| `logoFile` | `file` | ❌ |

**Success Response (200 OK):**

```json
{
  "statusCode": 200,
  "isSuccess": true,
  "message": "تم تحديث الملف الشخصي بنجاح.",
  "data": { /* نفس هيكل ProfileDto */ }
}
```

**Frontend UI Instructions:**

1. أرسل الحقول المعدلة فقط (وليس كل الحقول) داخل `FormData`
2. أظهر زر "حفظ" مع loading spinner
3. **عند النجاح:** اعرض Toast أخضر "تم الحفظ" وحدّث البيانات المعروضة
4. **عند فشل التحقق:** اعرض الأخطاء بجانب كل حقل
5. **ملاحظة:** إذا تم رفع ملف مستند (مثل الهوية)، ستعود حالة التحقق إلى `Pending`

---

## 🏷️ التصنيفات (Categories)

### BASE URL: `/api/categories`

---

#### 3.1 قائمة التصنيفات — `GET /api/categories`

**شرح العمل:**  
يعرض جميع التصنيفات المتاحة في السوق (مثل: بلاستيك، معادن، مواد كيميائية).

**المصادقة:** ❌ — عام

**Success Response (200 OK):**

```json
{
  "statusCode": 200,
  "isSuccess": true,
  "message": "تم جلب التصنيفات.",
  "data": [
    { "id": 1, "name": "بلاستيك", "parentId": null },
    { "id": 2, "name": "بولي إيثيلين", "parentId": 1 },
    { "id": 3, "name": "معادن", "parentId": null }
  ]
}
```

**Frontend UI Instructions:**

1. استدعِ هذا الـ endpoint عند فتح صفحة الإعلانات أو نموذج إنشاء إعلان لملء قائمة منسدلة (dropdown)
2. **لا تخزّن محلياً (cache)** — استدعِه في كل مرة تحتاج فيها التصنيفات (البيانات صغيرة)
3. يُستخدم هذا الـ endpoint بشكل أساسي لفلاتر البحث وإنشاء الإعلانات

---

#### 3.2 شجرة التصنيفات — `GET /api/categories/tree`

**شرح العمل:**  
يعرض التصنيفات في هيكل شجري (التصنيفات الرئيسية مع التصنيفات الفرعية تحتها).

**المصادقة:** ❌ — عام

**Success Response (200 OK):**

```json
{
  "statusCode": 200,
  "isSuccess": true,
  "message": "تم جلب شجرة التصنيفات.",
  "data": [
    {
      "id": 1,
      "name": "بلاستيك",
      "children": [
        { "id": 2, "name": "بولي إيثيلين", "children": [] },
        { "id": 5, "name": "بولي بروبيلين", "children": [] }
      ]
    }
  ]
}
```

**Frontend UI Instructions:**

1. استخدم هذا الـ endpoint إذا أردت عرض تصنيفات متداخلة (nested categories) بطريقة الـ Tree View
2. مناسب لشاشات الفلترة المتقدمة

---

#### 3.3 تصنيف واحد — `GET /api/categories/{id}`

**المصادقة:** ❌ — عام

**Success Response (200 OK):**

```json
{
  "statusCode": 200,
  "isSuccess": true,
  "data": { "id": 1, "name": "بلاستيك", "parentId": null }
}
```

---

#### 3.4 إنشاء تصنيف — `POST /api/categories`

**المصادقة:** ✅ Bearer Token  
**الصلاحية:** AdminOnly

```json
{
  "name": "تصنيف جديد",
  "parentId": null
}
```

#### 3.5 تحديث تصنيف — `PUT /api/categories/{id}`

**المصادقة:** ✅ Bearer Token, AdminOnly

#### 3.6 حذف تصنيف — `DELETE /api/categories/{id}`

**المصادقة:** ✅ Bearer Token, AdminOnly

---

## 📦 الإعلانات (Listings / Marketplace)

### BASE URL: `/api/listings`

---

#### 4.1 البحث الذكي — `POST /api/listings/smart-search`

**شرح العمل:**  
يستخدم الذكاء الاصطناعي لتحويل وصف نصي (مثلاً "عاوز 5 أطنان بولي إيثيلين من مصنع في العاشر") إلى فلاتر بحث منظمة ثم يعرض النتائج.

**المصادقة:** ❌ — عام

**Request Payload:**

```json
{
  "query": "عاوز 5 أطنان بولي إيثيلين من مصنع في العاشر من رمضان"
}
```

**Success Response (200 OK):**

```json
{
  "statusCode": 200,
  "isSuccess": true,
  "message": "تم تنفيذ البحث الذكي بنجاح.",
  "data": {
    "items": [ /* قائمة ListingDto */ ],
    "page": 1,
    "pageSize": 20,
    "totalCount": 5,
    "totalPages": 1
  }
}
```

**Frontend UI Instructions:**

1. أضف حقل بحث نصي كبير في أعلى صفحة السوق
2. عند الكتابة، استخدم debounce (200ms) قبل إرسال الطلب
3. أظهر الـ results في شبكة (grid) مثل نتائج البحث العادية
4. إذا كانت النتائج فارغة، اعرض رسالة "لم نجد نتائج، حاول بصياغة مختلفة"
5. **ملاحظة:** هذا الـ endpoint يستخدم AI وقد يستغرق 2-5 ثوانٍ — أظهر loading spinner

---

#### 4.2 الإعلانات المنشورة — `GET /api/listings`

**شرح العمل:**  
يعرض جميع الإعلانات المنشورة في السوق مع دعم الفلاتر والترقيم.

**المصادقة:** ❌ — عام

**Query Parameters:**

| المعامل | النوع | الشرح |
|---------|-------|-------|
| `page` | `int` | رقم الصفحة (يبدأ من 1) |
| `pageSize` | `int` | عدد العناصر في الصفحة (الحد الأقصى 50) |
| `categoryId` | `int?` | فلترة حسب التصنيف |
| `materialCondition` | `string?` | حالة الخامة (`New`, `Used`, `Scrap`, `ByProduct`) |
| `deliveryType` | `string?` | نوع التوصيل |
| `paymentMethod` | `string?` | طريقة الدفع |
| `minPrice` | `decimal?` | الحد الأدنى للسعر |
| `maxPrice` | `decimal?` | الحد الأقصى للسعر |
| `searchQuery` | `string?` | نص البحث الحر |
| `sortBy` | `string?` | الترتيب (`price_asc`, `price_desc`, `newest`, `oldest`) |

**Success Response (200 OK):**

```json
{
  "statusCode": 200,
  "isSuccess": true,
  "message": "تم جلب الإعلانات.",
  "data": {
    "items": [
      {
        "id": 1,
        "title": "بولي إيثيلين عالي الكثافة",
        "factoryAddress": "المنطقة الصناعية، العاشر من رمضان",
        "categoryName": "بلاستيك",
        "materialType": "بولي إيثيلين",
        "materialCondition": "New",
        "quantity": 5000,
        "measureUnit": "كجم",
        "minPrice": 24000,
        "maxPrice": 26000,
        "status": "Published",
        "createdAt": "2026-07-01T10:00:00Z",
        "publishedAt": "2026-07-02T10:00:00Z",
        "expiryDate": "2026-10-01T10:00:00Z",
        "mainImageUrl": "https://res.cloudinary.com/..."
      }
    ],
    "page": 1,
    "pageSize": 20,
    "totalCount": 100,
    "totalPages": 5
  }
}
```

**Frontend UI Instructions:**

1. هذه هي الصفحة الرئيسية للسوق — أنشئ شبكة (Grid) بعرض متجاوب
2. استخدم `mainImageUrl` في كل بطاقة Listing Card كصورة الخلفية الرئيسية (thumbnail)
   - إذا كان `mainImageUrl = null`، اعرض صورة placeholder افتراضية
3. أضف شريط فلاتر جانبي أو علوي يحتوي على جميع الفلاتر المذكورة
4. استخدم الترقيم اللانهائي (infinite scroll) أو pagination
5. **حالة التحميل:** اعرض Grid skeleton (8-12 بطاقة وهمية)
6. **حالة الخطأ:** اعرض رسالة "حدث خطأ في تحميل الإعلانات" مع زر "إعادة المحاولة"
7. **حالة فارغة:** اعرض "لا توجد إعلانات متاحة حالياً"
7. عند تغيير الفلاتر، أعد تحميل النتائج مع الحفاظ على scroll position

---

#### 4.3 إعلانات المصنع — `GET /api/listings/my-listings`

**شرح العمل:**  
يعرض جميع إعلانات المصنع المسجّل دخوله حالياً (بما في ذلك المسودات والمرفوضة).

**المصادقة:** ✅ Bearer Token

**Success Response (200 OK):** — قائمة `ListingDto`

**Frontend UI Instructions:**

1. استخدم هذا الـ endpoint في صفحة "إعلاناتي" (`/my-listings`)
2. أظهر حالة كل إعلان (`Draft`, `PendingApproval`, `Published`, `Rejected`, `Sold`)
3. أزرار الإجراءات: تعديل، نشر، حذف (حسب الحالة)

---

#### 4.4 تفاصيل إعلان — `GET /api/listings/{id}`

**المصادقة:** ❌ — عام

**Success Response (200 OK):** — `ListingDto` كامل مع كل التفاصيل والصور

**Frontend UI Instructions:**

1. صفحة تفاصيل الإعلان (`/listings/{id}`)
2. اعرض معرض صور (image gallery) مع التكبير
3. اعرض جميع التفاصيل: السعر، الكمية، حالة الخامة، اسم المصنع
4. **إذا كان المستخدم مسجلاً:** أظهر زر "شراء" أو "تقديم عرض"
5. **إذا لم يكن مسجلاً:** أظهر زر "سجّل للتواصل مع المورد"

---

#### 4.5 إنشاء إعلان — `POST /api/listings`

**المصادقة:** ✅ Bearer Token

**Request Payload:** `multipart/form-data`

| الحقل | النوع | إجباري |
|-------|-------|--------|
| `title` | `string` | ✅ |
| `description` | `string` | ✅ |
| `price` | `decimal` | ✅ |
| `quantity` | `decimal` | ✅ |
| `categoryId` | `int` | ✅ |
| `materialCondition` | `string` | ✅ |
| `deliveryType` | `string` | ❌ |
| `paymentMethod` | `string` | ❌ |
| `mediaFiles` | `List<file>` | ❌ (صور الخامة) |

**ملاحظة:** الحالة الابتدائية للإعلان هي `Draft`. يجب استدعاء `POST /api/listings/{id}/publish` لنشره.

**Frontend UI Instructions:**

1. أنشئ صفحة إنشاء إعلان (`/listings/create`) بنموذج متكامل
2. استخدم المعاينة المباشرة للصور المرفوعة
3. **عند النجاح:** وجّه المستخدم إلى صفحة الإعلان الجديد مع رسالة "تم الإنشاء كمسودة. يمكنك نشره الآن"
4. أظهر زر "نشر" بجانب الإعلان في حالة `Draft`

---

#### 4.6 تحديث إعلان — `PUT /api/listings/{id}`

**المصادقة:** ✅ Bearer Token

**Frontend UI Instructions:**

1. افتح صفحة التعديل بنفس نموذج الإنشاء ولكن مع تعبئة البيانات الموجودة
2. يمكن تعديل الإعلان فقط إذا كان في حالة `Draft`

---

#### 4.7 نشر إعلان — `POST /api/listings/{id}/publish`

**المصادقة:** ✅ Bearer Token

**شرح العمل:**  
يحوّل الإعلان من حالة `Draft` إلى `PendingApproval` (ينتظر موافقة الأدمن).

**Frontend UI Instructions:**

1. زر "نشر" في صفحة "إعلاناتي"
2. بعد النشر، يتغير status إلى `PendingApproval` مع رسالة "الإعلان في انتظار مراجعة الإدارة"

---

#### 4.8 حذف إعلان — `DELETE /api/listings/{id}`

**المصادقة:** ✅ Bearer Token

---

## 💰 عروض الشراء المبدئية (Preliminary Purchase Offers)

### BASE URL: `/api/PurchaseOffers`
### المصادقة: ✅ — جميع الـ endpoints تتطلب Bearer Token

> **سير العمل الكامل (Preliminary Offer Flow):**
>
> ```
> المشتري يرسل عرضاً مبدئياً
>         ↓ (إشعار offer_received للمورد)
> المورد يقبل أو يرفض
>         ├─ رفض ← إشعار offer_rejected للمشتري (ينتهي المسار)
>         └─ قبول ← تُفتح محادثة تفاوض تلقائياً + إشعار offer_accepted للمشتري برابط المحادثة
>                 ↓
> التفاوض في المحادثة ← المشتري (فقط) يضغط "إنشاء عقد" ← POST /api/chats/{chatId}/generate-contract
> ```
>
> **مهم:** قبول العرض المبدئي **لا ينشئ طلباً (Order)** — الطلب يُنشأ لاحقاً من داخل المحادثة عند إنشاء العقد.

---

#### 5.1 إرسال عرض شراء مبدئي — `POST /api/PurchaseOffers/create`

**شرح العمل:**  
يقوم المشتري بإرسال عرض شراء مبدئي لمورد على إعلان معين، ويحدد الكمية والسعر المطلوب. يُرسل إشعار `offer_received` للمورد فوراً (داخل التطبيق + SignalR + بريد إلكتروني). لا يمكن إرسال عرض جديد بينما لديك عرض معلق على نفس الخامة.

**Request Payload:**

```json
{
  "listingId": 1,
  "requestedQuantity": 1000,
  "offeredPricePerTon": 24.50,
  "buyerMessage": "مرحباً، أريد شراء 1000 طن من البولي إيثيلين"
}
```

| الحقل | النوع | إجباري | التحقق |
|-------|-------|--------|--------|
| `listingId` | `int` | ✅ | معرف إعلان موجود |
| `requestedQuantity` | `decimal` | ✅ | > 0 وأقل من الكمية المتاحة |
| `offeredPricePerTon` | `decimal` | ✅ | > 0 |
| `buyerMessage` | `string` | ❌ | حد أقصى 1000 حرف |

**Success Response (200 OK):**

```json
{
  "isSuccess": true,
  "data": true,
  "message": "تم إرسال العرض بنجاح."
}
```

**Frontend UI Instructions:**

1. أضف زر "إرسال عرض شراء" في صفحة تفاصيل الإعلان
2. افتح modal صغير يحتوي على حقول: الكمية، السعر للطن، رسالة اختيارية
3. **عند النجاح:** اعرض Toast أخضر "تم إرسال العرض"
4. **عند الفشل (عرض معلق):** اعرض رسالة الخطأ "لديك عرض معلق بالفعل على هذه الخامة"
5. **التنقل:** ابقَ في نفس الصفحة

---

#### 5.2 رد المورد على العرض — `PUT /api/PurchaseOffers/{id}/respond?isAccepted=true|false`

**شرح العمل:**  
يقبل المورد أو يرفض عرض الشراء المبدئي الوارد.
- **القبول:** تُفتح محادثة تفاوض تلقائياً بين الطرفين (أو يُعاد فتح المحادثة القائمة) مع رسالة ترحيبية من المورد، ويُرسل إشعار `offer_accepted` للمشتري برابط المحادثة. **لا يُنشأ طلب في هذه المرحلة.**
- **الرفض:** يُرسل إشعار `offer_rejected` للمشتري.

**Success Response (200 OK):**

```json
{
  "statusCode": 200,
  "isSuccess": true,
  "message": "تم قبول العرض وفتح محادثة التفاوض مع المشتري.",
  "data": {
    "offerId": 12,
    "isAccepted": true,
    "chatId": 10
  }
}
```

> عند الرفض تكون `isAccepted: false` و `chatId: null`.

**Frontend UI Instructions:**

1. في تبويب "العروض المستلمة" في صفحة العروض، اعرض زرين: "قبول" و"رفض"
2. **عند القبول:** وجّه المورد مباشرة إلى المحادثة `/chat/{data.chatId}` — اعرض Toast "تم قبول العرض وفتح محادثة التفاوض"
3. **عند الرفض:** اعرض Toast "تم رفض العرض وإخطار المشتري"

---

#### 5.3 سحب عرض معلق — `PUT /api/PurchaseOffers/{id}/withdraw`

**شرح العمل:**  
يسحب المشتري عرضه المبدئي طالما لم يرد عليه المورد بعد (الحالة `Pending` فقط). يُرسل إشعار `offer_updated` للمورد.

**Success Response (200 OK):** `{ "isSuccess": true, "message": "تم سحب العرض بنجاح." }`

---

#### 5.4 العروض التي أرسلتها — `GET /api/PurchaseOffers/my-sent-offers`

#### 5.5 العروض التي تلقيتها — `GET /api/PurchaseOffers/my-received-offers`

**Success Response (200 OK)** — قائمة `PurchaseOfferDto`:

```json
{
  "isSuccess": true,
  "data": [
    {
      "id": 12,
      "listingId": 1,
      "listingTitle": "بولي إيثيلين عالي الكثافة",
      "buyerId": 10,
      "requestedQuantity": 1000,
      "offeredPricePerTon": 24.50,
      "totalValue": 24500,
      "buyerMessage": "مرحباً، أريد شراء 1000 طن",
      "status": "Pending",
      "counterpartyCode": "FYD-2010",
      "createdAt": "2026-07-06T10:30:00Z",
      "chatId": null
    }
  ]
}
```

| الحقل | الشرح |
|-------|-------|
| `status` | `Pending`, `Accepted`, `Rejected`, `Withdrawn` |
| `counterpartyCode` | كود الطرف الآخر (للمشتري: كود المورد — للمورد: كود المشتري) |
| `chatId` | معرف محادثة التفاوض إن وُجدت (تظهر بعد قبول العرض) — استخدمه لزر "فتح المحادثة" |

---

## 🏪 عروض السوق (Market Offers)

### BASE URL: `/api/offers`
### المصادقة: ✅ — جميع الـ endpoints تتطلب Bearer Token

---

#### 6.1 العروض المرسلة — `GET /api/offers/sent`

#### 6.2 العروض المستلمة — `GET /api/offers/received`

**Query Parameters:** `?page=1&pageSize=10`

#### 6.3 تفاصيل عرض — `GET /api/offers/{id}/details`

#### 6.4 تقديم عرض من السوق — `POST /api/offers/submit`

**الصلاحية:** ✅ VerifiedFactoryOnly

**Request Payload:**

```json
{
  "listingId": 1,
  "agreedPrice": 24000,
  "agreedQuantity": 5000
}
```

#### 6.5 تحديث عرض — `PUT /api/offers/{id}/update`

#### 6.6 قبول عرض — `PUT /api/offers/{id}/accept`

#### 6.7 رفض أو إلغاء عرض — `PUT /api/offers/{id}/reject-or-cancel`

---

## 📋 الطلبات (Orders)

### BASE URL: `/api/orders`
### المصادقة: ✅ — جميع الـ endpoints تتطلب Bearer Token

---

#### 7.1 إنشاء طلب — `POST /api/orders`

**Request Payload:**

```json
{
  "listingId": 1,
  "quantity": 5000,
  "pricePerUnit": 24.50
}
```

#### 7.2 تفاصيل طلب — `GET /api/orders/{id}`

#### 7.3 مشترياتي — `GET /api/orders/my-purchases`

#### 7.4 مبيعاتي — `GET /api/orders/my-sales`

#### 7.5 تفاصيل طلب نشط — `GET /api/orders/{id}/details`

#### 7.6 إكمال طلب — `PUT /api/orders/{id}/complete`

#### 7.7 إلغاء طلب — `PUT /api/orders/{id}/cancel`

---

## 📄 العقود (Contracts)

### BASE URL: `/api/orders/{orderId}/contract`
### المصادقة: ✅ — جميع الـ endpoints تتطلب Bearer Token

سير عمل العقد الكامل:

```
InProgress (تفاوض/مسودة) → ContractReview (مراجعة المورد) → PaymentPending (بانتظار العربون) → BuyerPaid "قيد التجهيز" (بعد الدفع)
```

| المرحلة | `statusCode` | الحالة بالعربية | مَن يتحرك؟ |
|---------|--------------|------------------|------------|
| المشتري أنشأ الطلب من المحادثة ويعبّئ العقد | `InProgress` | قيد التشغيل | المشتري يقدّم العقد |
| العقد مُقدَّم وينتظر مراجعة المورد | `ContractReview` | العقد قيد المراجعة | المورد يقبل أو يرفض بسبب |
| المورد وقّع العقد | `PaymentPending` | بانتظار دفع العربون | المشتري يدفع العربون |
| المشتري دفع العربون (المبلغ في الضمان) | `BuyerPaid` | **قيد التجهيز** | المورد يجهّز الشحنة ويتابع طلبه النشط |

---

#### 8.1 نموذج العقد — `GET /api/orders/{orderId}/contract/form`

**شرح العمل:**  
يستعيد المشتري نموذج العقد الأولي المملوء مسبقاً ببيانات الطرفين (المشتري والبائع) وبنود الجزاءات.

**Success Response (200 OK):**

```json
{
  "statusCode": 200,
  "isSuccess": true,
  "data": {
    "orderId": 5,
    "orderCode": "FYD-2005",
    "listingTitle": "بولي إيثيلين عالي الكثافة",
    "buyer": {
      "userId": 10,
      "name": "أحمد",
      "factoryName": "مصنع الأمل",
      "factoryCode": "FYD-2010",
      "nationalId": "...",
      "commercialRegistryNo": "...",
      "taxCardNo": "..."
    },
    "seller": {
      "userId": 20,
      "name": "محمد",
      "factoryName": "مصنع النور",
      "factoryCode": "FYD-2020",
      "nationalId": "...",
      "commercialRegistryNo": "...",
      "taxCardNo": "..."
    },
    "agreedQuantity": 5000,
    "agreedPricePerUnit": 24.50,
    "agreedTotalPrice": 122500,
    "deliveryDate": "2026-08-01T00:00:00Z",
    "deliveryAddress": "المنطقة الصناعية، العاشر من رمضان",
    "downPaymentPercentage": 0.10,
    "downPaymentAmount": 12250,
    "commissionRate": 0.03,
    "platformCommission": 3675,
    "sellerTotalPayout": 8575,
    "penaltyClauses": [
      { "title": "buyer_cancellation", "arabicText": "إذا طلب المشتري إلغاء الطلب...", "rate": 1.0 },
      { "title": "seller_quality", "arabicText": "يضمن المورد أن جميع البضائع...", "rate": 0.10 },
      { "title": "seller_delay", "arabicText": "إذا فشل المورد في تسليم الكميات...", "rate": 0.005 }
    ]
  }
}
```

**Frontend UI Instructions:**

1. صفحة مراجعة العقد (`/orders/{orderId}/contract/form`)
2. اعرض جميع البيانات في تنسيق مشابه للعقد الورقي: معلومات الطرفين، بنود الاتفاق، البنود المالية، بنود الجزاءات
3. **حالة التحميل:** اعرض Skeleton للعقد
4. حقول قابلة للتعديل: الكمية، سعر الوحدة، تاريخ التسليم، عنوان التسليم
5. الحسابات المالية تتغير تلقائياً عند تعديل الكمية/السعر
6. زر "تقديم العقد" في الأسفل ← يستدعي `PUT /api/orders/{orderId}/contract`

---

#### 8.2 تقديم العقد — `PUT /api/orders/{orderId}/contract`

**شرح العمل:**  
يوقع المشتري العقد ويرسله إلى المورد للمراجعة. تتغير حالة الطلب إلى `ContractReview`.

**Request Payload:**

```json
{
  "agreedQuantity": 5000,
  "agreedPricePerUnit": 24.50,
  "deliveryDate": "2026-08-01T00:00:00Z",
  "deliveryAddress": "المنطقة الصناعية، العاشر من رمضان"
}
```

**Frontend UI Instructions:**

1. زر "تقديم العقد" في أسفل صفحة النموذج
2. **عند النجاح:** اعرض Toast أخضر "تم تقديم العقد، في انتظار مراجعة المورد"
3. **التنقل:** وجّه المستخدم إلى صفحة تفاصيل الطلب (`/orders/{orderId}`)
4. الآن يظهر للمورد إشعار "عقد جديد بانتظار المراجعة"

---

#### 8.3 عرض العقد — `GET /api/orders/{orderId}/contract`

**شرح العمل:**  
يستعيد العقد الحالي (لكلا الطرفين — المشتري والبائع) مع جميع التفاصيل والتوقيعات وحالة الدفع.

**Success Response (200 OK):** — `ContractResponseDto` كامل

> **مهم:** يحتوي الرد على حقلين للحالة:
> - `status`: نص عربي للعرض المباشر (مثل "قيد التجهيز")
> - `statusCode`: قيمة ثابتة للمنطق البرمجي (`InProgress`, `ContractReview`, `PaymentPending`, `BuyerPaid`, `Completed`, `Cancelled`) — استخدمها لإظهار/إخفاء الأزرار وليس النص العربي

**Frontend UI Instructions:**

1. صفحة تفاصيل العقد (`/orders/{orderId}/contract`)
2. اعرض حالة التوقيعات:
   - `isSignedByBuyer: true` ✅
   - `isSignedBySeller: true/false` ⬜
3. اعرض حالة الدفع: `isDownPaymentPaid`
4. إذا كان الـ `ContractUrl` موجوداً، أظهر زر "تحميل PDF العقد"
5. **للمورد:** أظهر زر "قبول العقد" (أخضر) و "رفض العقد" (أحمر)

---

#### 8.4 قبول العقد — `PUT /api/orders/{orderId}/contract/accept`

**شرح العمل:**  
يوقع المورد العقد ويقبله. تتغير حالة الطلب إلى `PaymentPending`.

**Frontend UI Instructions:**

1. زر "قبول العقد" في صفحة العقد (للمورد فقط)
2. اعرض modal تأكيد: "هل أنت متأكد من قبول العقد؟"
3. **عند النجاح:** اعرض Toast أخضر "تم قبول العقد. في انتظار دفع العربون من المشتري"
4. **التنقل:** وجّه إلى `/orders/{orderId}`
5. يتم إرسال إشعار للمشتري بدفع العربون

---

#### 8.5 رفض العقد — `PUT /api/orders/{orderId}/contract/decline`

**شرح العمل:**  
يرفض المورد العقد مع إرفاق سبب الرفض. تعود حالة الطلب إلى `InProgress`.

**Request Payload:**

```json
{
  "reason": "السعر المتفق عليه غير مناسب. نرجو إعادة التفاوض."
}
```

**Frontend UI Instructions:**

1. زر "رفض العقد" يفتح modal به textarea لكتابة سبب الرفض
2. **عند النجاح:** اعرض Toast أصفر "تم رفض العقد، يمكن للمشتري تعديله وإعادة إرساله"
3. **التنقل:** ابقَ في صفحة الطلب

---

#### 8.6 ملخص الدفع — `GET /api/orders/{orderId}/contract/payment-summary`

**شرح العمل:**  
يعرض ملخص الدفع قبل الشروع في عملية الدفع.

**Success Response (200 OK):**

```json
{
  "statusCode": 200,
  "isSuccess": true,
  "data": {
    "orderId": 5,
    "orderCode": "FYD-2005",
    "listingTitle": "بولي إيثيلين عالي الكثافة",
    "agreedQuantity": 5000,
    "agreedPricePerUnit": 24.50,
    "agreedTotalPrice": 122500,
    "downPaymentPercentage": 0.10,
    "downPaymentAmount": 12250,
    "commissionRate": 0.03
  }
}
```

**Frontend UI Instructions:**

1. اعرض ملخص الدفع في صفحة الدفع قبل إظهار نموذج الدفع
2. أظهر تفصيلاً: "المبلغ الإجمالي: X ج.م — العربون (10%): Y ج.م — عمولة المنصة (3%): Z ج.م"
3. هذا هو المبلغ الذي سيدفعه المشتري

---

#### 8.7 دفع العربون (الطريقة القديمة) — `POST /api/orders/{orderId}/contract/pay`

**شرح العمل:**  
يبدأ عملية الدفع عبر بوابة الدفع. يرجع رابط الدفع الذي يعيد توجيه المستخدم إليه.

**Success Response (200 OK):**

```json
{
  "statusCode": 200,
  "isSuccess": true,
  "data": {
    "orderId": 5,
    "amount": 12250,
    "paymentUrl": "/api/payments/simulated-callback?orderId=5&amount=12250&status=completed",
    "status": "pending"
  }
}
```

**Frontend UI Instructions:**

1. بعد استلام الـ `paymentUrl`، وجّه المستخدم إلى هذا الرابط مباشرة
2. الرابط سينتقل تلقائياً إلى `GET /api/payments/simulated-callback` ويؤكد الدفع
3. للمزيد من التحكم، استخدم `POST /api/payments/charge/{orderId}` بدلاً من هذه الطريقة

---

## 💳 المدفوعات (Payments)

### BASE URL: `/api/payments`

---

#### 9.1 دفع العربون (بطاقة مباشرة) — `POST /api/payments/charge/{orderId}`

**شرح العمل:**  
الطريقة المُوصى بها للدفع. يقوم المشتري بإدخال بيانات بطاقته مباشرة في الواجهة الأمامية. يقوم الباك إند بمحاكاة معالجة الدفع والتحقق من صحة بيانات البطاقة.

**المصادقة:** ✅ Bearer Token (المشتري فقط)

**Request Payload:**

```json
{
  "cardHolderName": "Ahmed Mohamed",
  "cardNumber": "4111111111111111",
  "expiryDate": "12/28",
  "cvv": "123",
  "amount": 12250.00
}
```

**قواعد التحقق في الواجهة الأمامية:**

| الحقل | القواعد |
|-------|---------|
| `cardNumber` | 16 رقمًا بالضبط، أرقام فقط |
| `expiryDate` | صيغة `MM/yy`، تاريخ انتهاء مستقبلي |
| `cvv` | 3 أو 4 أرقام |
| `amount` | يجب أن يطابق `downPaymentAmount` من ملخص الدفع |

**Success Response (200 OK):**

```json
{
  "statusCode": 200,
  "isSuccess": true,
  "message": "تم دفع العربون بنجاح. العقد ساري المفعول.",
  "data": {
    "success": true,
    "message": "Down payment of 12250.00 EGP has been paid successfully. The contract is now active.",
    "transactionId": "FYD-TXN-5-20260706143000",
    "amountPaid": 12250.00,
    "contractPdfUrl": "https://res.cloudinary.com/..."
  }
}
```

**Frontend UI Instructions:**

1. **قبل الدفع:** اعرض ملخص الدفع (من `GET /api/orders/{orderId}/contract/payment-summary`)
2. أنشئ نموذج بطاقة احترافي مع:
   - Card Number: حقن تلقائي للمسافات بعد كل 4 أرقام (فقط للعرض)
   - Expiry Date: إضافة `/` تلقائياً بعد الشهر
   - CVV: input مخفي
   - Card Holder Name: أحرف فقط
3. **عند الإرسال:**
   - نفذ validation محلي أولاً (قبل إرسال الطلب)
   - اعرض شاشة تحميل كاملة (full-screen overlay) مع رسالة "جاري معالجة الدفع..."
4. **عند النجاح:**
   - اعرض شاشة نجاح (Success Checkmark Screen):
     - ✅ أيقونة خضراء كبيرة
     - "تم دفع العربون بنجاح"
     - رقم المعاملة: `FYD-TXN-5-20260706143000`
     - المبلغ المدفوع: `12,250.00 ج.م`
     - زر "تحميل PDF العقد" ← يفتح `data.contractPdfUrl` في نافذة جديدة
     - زر "عرض الطلب" ← `/orders/{orderId}`
5. **عند الفشل:**
   - اعرض Toast أحمر مع رسالة الخطأ
   - إذا كان الخطأ في `amount`، أعد توجيه المستخدم إلى ملخص الدفع

**ماذا يحدث في الباك إند بعد الدفع الناجح؟**

1. حالة الطلب تتغير إلى `BuyerPaid` وتظهر للطرفين بالعربية **"قيد التجهيز"**
2. المبلغ يُجمّد في محفظة الضمان (Escrow Freeze Transaction)
3. يُرسل إشعار `down_payment_received` للمورد: "قام المشتري بدفع العربون... يمكنك متابعة طلبك النشط" برابط `/orders/{orderId}`
4. يُرسل إشعار `payment_confirmed` للمشتري
5. يُرفع عقد PDF النهائي بتوقيعَي الطرفين على Cloudinary

---

#### 9.2 Webhook Paymob — `POST /api/payments/webhook?orderId={id}&status=completed`

**المصادقة:** ❌ — عام (يتم استدعاؤه من Paymob)

#### 9.3 Simulated Callback — `GET /api/payments/simulated-callback?orderId={id}&status=completed`

**المصادقة:** ❌ — عام  
**ملاحظة:** هذا الـ endpoint يستقبل GET (للتوجيه من المتصفح) أو POST. يُستخدم كـ fallback للطريقة القديمة.

---

## 🔔 الإشعارات (Notifications)

### BASE URL: `/api/notifications`
### المصادقة: ✅ — جميع الـ endpoints تتطلب Bearer Token

---

#### 10.1 قائمة الإشعارات — `GET /api/notifications`

**Query Parameters:** `?page=1&pageSize=20`

**Success Response (200 OK):**

```json
{
  "statusCode": 200,
  "isSuccess": true,
  "data": {
    "items": [
      {
        "id": 100,
        "title": "تم دفع العربون",
        "message": "تم دفع العربون (10%) على بولي إيثيلين عالي الكثافة. العقد ساري المفعول.",
        "type": "down_payment_received",
        "relatedLink": "/orders/5",
        "isRead": false,
        "createdAt": "2026-07-06T10:30:00Z"
      }
    ],
    "page": 1,
    "pageSize": 20,
    "totalCount": 5,
    "totalPages": 1
  }
}
```

**Frontend UI Instructions:**

1. اعرض الإشعارات في قائمة منسدلة (dropdown) في شريط التنقل (navbar)
2. أو في صفحة منفصلة `/notifications`
3. الإشعارات غير المقروءة لها خلفية مميزة

---

#### 10.2 عدد الإشعارات غير المقروءة — `GET /api/notifications/unread-count`

**Success Response (200 OK):**

```json
{
  "statusCode": 200,
  "data": 3
}
```

**Frontend UI Instructions:**

1. اعرض badge أحمر بعدد الإشعارات غير المقروءة في أيقونة الجرس في الـ navbar
2. استدعِ هذا الـ endpoint عند تحميل الصفحة وعند استلام إشعار جديد عبر SignalR

---

#### 10.3 تعليم إشعار كمقروء — `PUT /api/notifications/{id}/read`

#### 10.4 تعليم الكل مقروء — `PUT /api/notifications/read-all`

---

## 💬 المحادثات (Chats)

### BASE URL: `/api/chats`
### المصادقة: ✅ — جميع الـ endpoints تتطلب Bearer Token

---

#### 11.1 قائمة المحادثات — `GET /api/chats`

#### 11.2 إنشاء محادثة — `POST /api/chats`

**Request Payload:**

```json
{
  "receiverId": 20,
  "listingId": 1,
  "initialMessage": "مرحباً، أنا مهتم بمنتجك"
}
```

#### 11.3 تفاصيل محادثة — `GET /api/chats/{id}`

#### 11.4 إرسال رسالة — `POST /api/chats/{id}/messages`

```json
{
  "content": "هل يمكنك تخفيض السعر؟",
  "messageType": "Text"
}
```

#### 11.5 تعليم كمقروء — `PUT /api/chats/{id}/read`

#### 11.6 تحديث حالة المحادثة — `PUT /api/chats/{id}/status`

```json
"Closed"
```

#### 11.7 إنشاء طلب من المحادثة — `POST /api/chats/{chatId}/generate-contract`

**شرح العمل:**  
ينشئ طلباً جديداً (Order) من المحادثة الحالية ويوجّه المستخدم إلى نموذج العقد. يمكن للمشتري فقط استدعاء هذه النقطة. هذا هو الرابط بين **المحادثة** و **العقد**.

**المصادقة:** ✅ Bearer Token (المشتري فقط)

**Request:** لا يحتوي على Body

**Success Response (200 OK):**

```json
{
  "statusCode": 200,
  "isSuccess": true,
  "message": "تم إنشاء الطلب بنجاح. يمكنك الآن تعبئة نموذج العقد.",
  "data": {
    "orderId": 42,
    "chatId": 10,
    "redirectUrl": "/orders/42/contract/form"
  }
}
```

**Frontend UI Instructions:**

1. أضف زر **"إنشاء عقد"** (Generate Contract) في واجهة المحادثة (أسفل آخر رسالة أو في شريط الإجراءات)
2. الزر يظهر فقط للمشتري (وليس للمورد)
3. عند الضغط:
   - أظهر Modal تأكيد: "هل تريد إنشاء عقد بناءً على الاتفاق في المحادثة؟"
   - عند التأكيد، استدعِ `POST /api/chats/{chatId}/generate-contract`
4. **عند النجاح:**
   - وجّه المستخدم إلى `data.redirectUrl` وهو `/orders/{orderId}/contract/form`
   - هذا يفتح نموذج العقد المملوء مسبقاً ببيانات الخامة
5. **عند الفشل:**
   - "يوجد طلب نشط بالفعل لهذه الخامة" → وجّه إلى الطلب الموجود
   - "فقط المشتري يمكنه إنشاء عقد" → اخفِ الزر عن المورد

---

## ⚖️ النزاعات (Disputes)

### BASE URL: `/api/disputes`
### المصادقة: ✅ — جميع الـ endpoints تتطلب Bearer Token

---

#### 12.1 قائمة نزاعاتي — `GET /api/disputes`

#### 12.2 تفاصيل نزاع — `GET /api/disputes/{id}`

#### 12.3 إنشاء نزاع — `POST /api/disputes`

```json
{
  "orderId": 5,
  "reason": "Delay",
  "description": "تأخر المورد في التسليم لمدة 5 أيام بدون عذر"
}
```

#### 12.4 حذف نزاع — `DELETE /api/disputes/{id}` (AdminOnly)

---

## 📁 المستندات (Documents)

### BASE URL: `/api/documents`

---

#### 13.1 رفع مستند KYB — `POST /api/documents/factories/{factoryId}`

**Request Payload:** `multipart/form-data`

| الحقل | النوع | إجباري |
|-------|-------|--------|
| `file` | `file` | ✅ (≤20MB) |
| `documentType` | `string` | ✅ (مثل `CommercialRegistry`, `TaxCard`, `NationalId`) |

#### 13.2 قائمة مستندات المصنع — `GET /api/documents/factories/{factoryId}`

---

## 🤖 التحقق (Verification / KYB)

### BASE URL: `/api/verification`

---

#### 14.1 استخراج بيانات من المستندات — `POST /api/verification/extract`

**المصادقة:** ❌ — عام (مع تحديد معدل الطلبات بـ 5/دقيقة)

**شرح العمل:**  
يرفع المستخدم مستندات KYB (قبل التسجيل) لاستخراج البيانات منها عبر الذكاء الاصطناعي وعرضها للمستخدم للمراجعة.

**Request Payload:** `multipart/form-data`

#### 14.2 قائمة حالات التحقق — `GET /api/verification/cases?status=UnderReview` (Admin)

#### 14.3 نتيجة AI لحالة تحقق — `GET /api/verification/cases/{caseId}/ai-result` (Admin)

#### 14.4 إعادة تشغيل AI — `POST /api/verification/factories/{factoryId}/ai-run` (Admin)

#### 14.5 قرار المسؤول — `POST /api/verification/cases/{caseId}/decision` (Admin)

```json
{
  "decision": "Approved",
  "notes": "جميع المستندات سليمة",
  "reviewerId": 1
}
```

---

## 📊 لوحة التحكم (Dashboard)

### BASE URL: `/api/dashboard`
### المصادقة: ✅ Bearer Token

---

#### 15.1 الإحصائيات — `GET /api/dashboard/stats`

#### 15.2 النظرة العامة — `GET /api/dashboard/overview`

---

## 🛡️ لوحة الإدارة (Admin)

### BASE URL: `/api/admin`
### المصادقة: ✅ Bearer Token — **يتطلب دور Admin**

---

#### 16.1 نظرة عامة — `GET /api/admin/dashboard`

#### 16.2 طلبات KYB المعلقة — `GET /api/admin/pending-kyb`

#### 16.3 تفاصيل طلب KYB — `GET /api/admin/kyb-details/{caseId}`

#### 16.4 قرار KYB — `POST /api/admin/kyb-decision/{caseId}`

```json
{
  "isApproved": true,
  "rejectionReason": null
}
```

#### 16.5 إدارة المستخدمين — `GET /api/admin/users?search=&onlySuspended=false`

#### 16.6 تعليق/إلغاء تعليق مستخدم — `POST /api/admin/toggle-suspension/{userId}`

#### 16.7 النزاعات — `GET /api/admin/disputes?status=Open`

#### 16.8 تفاصيل نزاع — `GET /api/admin/disputes/{disputeId}`

#### 16.9 حل نزاع — `POST /api/admin/disputes/{disputeId}/resolve`

```json
{
  "resolution": "RefundBuyer",
  "notes": "تم التأكد من تأخير المورد، تم رد العربون للمشتري"
}
```

#### 16.10 الطلبات والإسكرو — `GET /api/admin/orders-escrow`

#### 16.11 إصدار يدوي للإسكرو — `POST /api/admin/finance/escrow/{orderId}/release`

#### 16.12 سجل النظام — `GET /api/admin/system-logs`

#### 16.13 تنزيل سجل النظام — `GET /api/admin/system-logs/download`

#### 16.14 مسح سجل النظام — `DELETE /api/admin/system-logs/clear`

#### 16.15 الإعلانات المعلقة — `GET /api/admin/pending-listings`

#### 16.16 قرار الإعلان — `POST /api/admin/listings/{listingId}/decide?isApproved=true`

#### 16.17 المالية — `GET /api/admin/finance/refunds-profits`

#### 16.18 دفتر الأستاذ — `GET /api/admin/finance/ledger`

#### 16.19 إعدادات الدفع — `GET /api/admin/payment-settings`

#### 16.20 تحديث إعدادات الدفع — `POST /api/admin/payment-settings`

#### 16.21 التحليلات — `GET /api/admin/analytics/performance`

#### 16.22 تقارير المبيعات — `GET /api/admin/analytics/sales-reports`

#### 16.23 إرسال رسالة في نزاع — `POST /api/admin/disputes/{disputeId}/messages`

```json
{
  "messageText": "يرجى تزويدنا بإثبات التسليم خلال 48 ساعة"
}
```

---

## ⚡ Real-time Infrastructure (SignalR Hubs)

### الاتصال المباشر (SignalR)

النظام يستخدم SignalR للاتصال الفوري (real-time) للإشعارات والمحادثات.

---

#### 17.1 Hub الإشعارات — `/hubs/notifications`

**عنوان الاتصال:**

```
wss://{base_url}/hubs/notifications?access_token={jwt_token}
```

أو عبر `negotiate`:

```javascript
const connection = new signalR.HubConnectionBuilder()
  .withUrl("/hubs/notifications", {
    accessTokenFactory: () => localStorage.getItem("token")
  })
  .withAutomaticReconnect()
  .build();
```

**المصادقة:** ✅ — يتطلب JWT Token (يُمرَّر كـ `access_token` في الـ Query String)

**طريقة عمل الـ Hub:**
- عند الاتصال، ينضم المستخدم تلقائياً إلى مجموعة باسم `notifications_{userId}`
- عند قطع الاتصال، يغادر المجموعة تلقائياً

**الأحداث التي يجب أن تستمع إليها الواجهة الأمامية:**

| اسم الحدث | الباي لود | الشرح |
|-----------|-----------|-------|
| `ReceiveNotification` | `NotificationDto` | يتم استدعاؤه عند إنشاء إشعار جديد للمستخدم |

**NotificationDto (البيانات المرسلة):**

```json
{
  "id": 100,
  "title": "تم دفع العربون",
  "message": "تم دفع العربون (10%) على بولي إيثيلين عالي الكثافة. العقد ساري المفعول.",
  "type": "down_payment_received",
  "relatedLink": "/orders/5",
  "isRead": false,
  "createdAt": "2026-07-06T10:30:00Z"
}
```

**كود JavaScript للاستماع:**

```javascript
connection.on("ReceiveNotification", (notification) => {
  // 1. اعرض Toast أو إشعار متصفح
  showToast(notification.title, notification.message);
  
  // 2. حدّث badge العدد غير المقروء
  updateUnreadBadge(prev => prev + 1);
  
  // 3. أضف الإشعار إلى قائمة الإشعارات في الـ state
  addNotificationToList(notification);
});
```

**Frontend UI Instructions:**

1. **عند تسجيل دخول المستخدم:** ابدأ اتصال SignalR
2. **عند تسجيل خروج المستخدم:** أوقف اتصال SignalR
3. **إعادة الاتصال التلقائي:** استخدم `withAutomaticReconnect()` لضمان استمرار الاتصال
4. **عند استلام `ReceiveNotification`:**
   - اعرض Toast في أعلى/أسفل الشاشة لمدة 5 ثوانٍ
   - إذا كان الـ `relatedLink` موجوداً، اجعل الـ Toast قابل للنقر لتوجيه المستخدم إلى الصفحة المناسبة
   - حدّث عدد الإشعارات غير المقروءة في شريط التنقل
   - شغّل صوت إشعار قصير (اختياري)
5. **الأصوات:** استخدم صوتاً مختلفاً حسب نوع الإشعار (`type`):
   - `down_payment_received`: صوت المال
   - `contract_generated`: صوت الوثائق
   - `offer_received`: صوت الإشعار العادي

---

#### 17.2 Hub المحادثات — `/hubs/chat`

**عنوان الاتصال:**

```
wss://{base_url}/hubs/chat?access_token={jwt_token}
```

**المصادقة:** ✅ — يتطلب JWT Token

**طريقة عمل الـ Hub:**
- عند الاتصال، ينضم المستخدم إلى مجموعة باسم `user_{userId}` (للإشعارات العامة مثل "وصلتك رسالة جديدة")
- يمكن للمستخدم الانضمام إلى غرفة محادثة محددة باسم `chat_{chatId}`

**الأساليب (Methods) التي يمكن للواجهة الأمامية استدعاؤها:**

| اسم الميثود | المعاملات | الشرح |
|-------------|-----------|-------|
| `JoinChatGroup` | `chatId: int` | الانضمام إلى غرفة محادثة معينة لتلقي الرسائل |
| `LeaveChatGroup` | `chatId: int` | مغادرة غرفة محادثة |

**الأحداث التي يجب أن تستمع إليها الواجهة الأمامية:**

| اسم الحدث | الباي لود | الشرح |
|-----------|-----------|-------|
| `ReceiveMessage` | `MessageDto` | رسالة جديدة في المحادثة (يجب الانضمام إلى `chat_{chatId}` أولاً) |
| `ChatListUpdated` | `{ chatId, lastMessage }` | تحديث قائمة المحادثات (يصل لمجموعة `user_{userId}` دون الحاجة لفتح المحادثة) |

**MessageDto:**

```json
{
  "id": 500,
  "chatId": 10,
  "senderId": 20,
  "senderName": "محمد",
  "content": "مرحباً، السعر نهائي",
  "messageType": "Text",
  "sentAt": "2026-07-06T10:30:00Z"
}
```

**كود JavaScript للاستماع:**

```javascript
const connection = new signalR.HubConnectionBuilder()
  .withUrl("/hubs/chat", {
    accessTokenFactory: () => localStorage.getItem("token")
  })
  .withAutomaticReconnect()
  .build();

// استمع للرسائل الجديدة
connection.on("ReceiveMessage", (message) => {
  addMessageToChat(message); // يصل فقط لمن انضم إلى غرفة المحادثة chat_{chatId}
});

// تحديث قائمة المحادثات (يصل دائماً لمجموعة user_{userId})
connection.on("ChatListUpdated", ({ chatId, lastMessage }) => {
  refreshChatListEntry(chatId, lastMessage);
});

// انضم لغرفة المحادثة عند فتحها
function openChat(chatId) {
  connection.invoke("JoinChatGroup", chatId);
  currentChatId = chatId;
}
```

**Frontend UI Instructions:**

1. **عند فتح صفحة المحادثات:** ابدأ اتصال SignalR
2. **عند فتح محادثة محددة:** استدعِ `JoinChatGroup(chatId)`
3. **عند إرسال رسالة:** استخدم `POST /api/chats/{id}/messages` (وليس SignalR)
   - بعد نجاح الطلب، سيتم بث الرسالة عبر SignalR إلى جميع أعضاء المجموعة
   - هذا يضمن تخزين الرسالة في قاعدة البيانات أولاً
4. **عند استلام `NewMessage`:**
   - إذا كنت في نفس المحادثة: أضف الرسالة إلى نهاية الشاشة
   - إذا كنت في محادثة أخرى: اعرض إشعار صغير "رسالة جديدة من {name}"
5. **عند مغادرة صفحة المحادثة:** استدعِ `LeaveChatGroup(chatId)`

---

## 📊 جدول أنواع الإشعارات الكامل

| نوع الإشعار (`type`) | متى يُرسل؟ | إلى من؟ | `relatedLink` | يُرسل إيميل؟ |
|---------------------|------------|---------|---------------|-------------|
| `offer_received` | وصول عرض شراء مبدئي جديد | البائع | `/offers/received` | ✅ |
| `offer_accepted` | قبول العرض المبدئي (فتح محادثة التفاوض) | المشتري | `/chat/{chatId}` | ✅ |
| `offer_rejected` | رفض العرض المبدئي | المشتري | `/offers/sent` | ✅ |
| `offer_updated` | تحديث/سحب العرض | الطرف الآخر | `/offers/received` | ✅ |
| `order_created` | إنشاء طلب جديد | البائع | `/orders/{id}` | ✅ |
| `order_completed` | اكتمال الطلب | الطرفين | `/orders/{id}` | ✅ |
| `order_cancelled` | إلغاء الطلب | الطرفين | — | ✅ |
| `down_payment_received` | دفع العربون — الطلب "قيد التجهيز" | البائع | `/orders/{id}` | ✅ |
| `payment_confirmed` | تأكيد الدفع | المشتري | `/orders/{id}` | ✅ |
| `contract_generated` | المشتري قدّم عقداً للمراجعة | المورد | `/orders/{id}/contract` | ✅ |
| `contract_accepted` | قبول العقد — ادفع العربون | المشتري | `/orders/{id}/payment` | ✅ |
| `contract_declined` | رفض العقد مع السبب | المشتري | `/orders/{id}/contract` | ✅ |
| `delivery_confirmed` | تأكيد التسليم | الطرفين | `/orders/{id}` | ✅ |
| `escrow_released` | تحرير العربون | المورد | `/orders/{id}` | ✅ |
| `commission_deducted` | خصم العمولة | المورد | `/orders/{id}` | ✅ |
| `account_verified` | توثيق الحساب | المستخدم | — | ✅ |
| `account_rejected` | رفض التوثيق | المستخدم | — | ✅ |
| `dispute_filed` | فتح نزاع | الطرف الآخر + الأدمن | — | ✅ |
| `dispute_resolved` | حل النزاع | الطرفين | — | ✅ |

---

## 🧭 التنقل بين الصفحات — خريطة الـ Frontend Routes

| المسار في الفرونت إند | الوصف | الـ API المرتبط |
|----------------------|-------|-----------------|
| `/login` | تسجيل الدخول | `POST /api/auth/login` |
| `/register` | تسجيل مصنع جديد | `POST /api/auth/register-factory` |
| `/confirm-email` | تأكيد البريد الإلكتروني | `GET /api/auth/confirm-email` |
| `/forgot-password` | نسيت كلمة المرور | `POST /api/auth/forgot-password` |
| `/reset-password` | إعادة تعيين كلمة المرور | `POST /api/auth/reset-password` |
| `/marketplace` | السوق (الإعلانات المنشورة) | `GET /api/listings` |
| `/listings/:id` | تفاصيل إعلان | `GET /api/listings/{id}` |
| `/listings/create` | إنشاء إعلان جديد | `POST /api/listings` |
| `/my-listings` | إعلاناتي | `GET /api/listings/my-listings` |
| `/offers/sent` | العروض المرسلة | `GET /api/offers/sent` |
| `/offers/received` | العروض المستلمة | `GET /api/offers/received` |
| `/orders/my-purchases` | مشترياتي | `GET /api/orders/my-purchases` |
| `/orders/my-sales` | مبيعاتي | `GET /api/orders/my-sales` |
| `/orders/:id` | تفاصيل الطلب | `GET /api/orders/{id}` |
| `/orders/:id/contract` | العقد | `GET /api/orders/{orderId}/contract` |
| `/orders/:id/contract/form` | نموذج العقد (للمشتري) | `GET /api/orders/{orderId}/contract/form` |
| `/orders/:id/payment` | الدفع | `GET /api/orders/{orderId}/contract/payment-summary` |
| `/chat` | قائمة المحادثات | `GET /api/chats` |
| `/chat/:id` | نافذة المحادثة | `GET /api/chats/{id}` |
| `/disputes` | النزاعات | `GET /api/disputes` |
| `/disputes/create` | إنشاء نزاع | `POST /api/disputes` |
| `/profile` | الملف الشخصي | `GET /api/profile` |
| `/notifications` | الإشعارات | `GET /api/notifications` |
| `/admin/dashboard` | لوحة تحكم الأدمن | `GET /api/admin/dashboard` |
| `/admin/kyb` | طلبات KYB | `GET /api/admin/pending-kyb` |
| `/admin/users` | إدارة المستخدمين | `GET /api/admin/users` |
| `/admin/disputes` | إدارة النزاعات | `GET /api/admin/disputes` |
| `/admin/listings` | إدارة الإعلانات | `GET /api/admin/pending-listings` |
| `/admin/finance` | المالية والإسكرو | `GET /api/admin/orders-escrow` |

---

## ✅ قائمة التحقق للفرونت إند (Checklist)

قبل إطلاق التطبيق، تأكد من:

- [ ] جميع الـ endpoints تستخدم `BaseResponse` المغلف
- [ ] جميع الـ requests تفشل بشكل رشيق (graceful error handling)
- [ ] الـ JWT token يُحفظ بعد تسجيل الدخول ويُرسل مع كل طلب
- [ ] التوكين منتهي الصلاحية يُكتشف ويعيد توجيه المستخدم إلى `/login`
- [ ] اتصال SignalR يبدأ بعد تسجيل الدخول ويتوقف بعد تسجيل الخروج
- [ ] إعادة الاتصال التلقائي لـ SignalR يعمل بشكل صحيح
- [ ] الـ unread badge يتحدّث فورياً عند استلام `ReceiveNotification`
- [ ] جميع النماذج لديها validation قبل الإرسال
- [ ] جميع الـ requests لديها loading state (spinner/skeleton)
- [ ] جميع الأخطاء تُعرض للمستخدم بطريقة مفهومة
- [ ] حالة `401 Unauthorized` تُعامل كتوجيه إلى `/login`

---

> **نهاية الدليل.**  
> هذا المستند هو العقد التقني الرسمي. أي تغيير في الـ API يجب أن ينعكس هنا فوراً.
