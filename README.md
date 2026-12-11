<div align="center">

<img src="Assets/Branding/nasseq-logo-on-dark.svg" alt="Nasseq Logo" width="240" />

<h3>مساحة العمل الزجاجية المتكاملة لنظام Windows 11 · Liquid-Glass Workspace & Switcher</h3>

<p>
  <strong>نسّق (Nasseq)</strong> هو تطبيق سطح مكتب عصري مبني بـ <strong>WinUI 3 &amp; .NET 10</strong> يمنحك واجهة زجاجية ضبابية فائقة النعومة (<code>Glassmorphism</code>)، مبدّل نوافذ ومشغّلات وسائط دائري تفاعلي، ويدجتات حية، مجلدات ذكية، شريط Dock عائم، وتخصيص كامل لسطح المكتب وشريط المهام — يعمل فوراً دون أي متطلبات خارجية.
</p>

<p>
  <a href="https://github.com/AhmedKassab287/Nasseq/releases/latest">
    <img src="https://img.shields.io/github/v/release/AhmedKassab287/Nasseq?style=for-the-badge&color=FF3B4E&label=Latest%20Release" alt="Latest Release" />
  </a>
  <img src="https://img.shields.io/badge/Windows%2011-x64-0A84FF?style=for-the-badge&logo=windows" alt="Windows 11 x64" />
  <img src="https://img.shields.io/badge/.NET%2010-WinUI%203-7C3AED?style=for-the-badge" alt=".NET 10 WinUI 3" />
  <img src="https://img.shields.io/badge/Self--Contained-Zero%20Prerequisites-10B981?style=for-the-badge" alt="Self-Contained" />
  <a href="https://akass.dev">
    <img src="https://img.shields.io/badge/Author-AKASS%20(akass.dev)-1E293B?style=for-the-badge" alt="AKASS" />
  </a>
</p>

<p>
  <a href="#-التحميل-والتثبيت">التحميل والتثبيت</a> ·
  <a href="#-لقطات-الشاشة">لقطات الشاشة</a> ·
  <a href="#-المميزات-الرئيسية">المميزات</a> ·
  <a href="#-الاختصارات-الافتراضية">الاختصارات</a> ·
  <a href="#-english-overview">English Overview</a>
</p>

</div>

---

## 📸 لقطات الشاشة

### الواجهة الرئيسية (`Workspace Hub`) وسطح المكتب المنظّم (`Desktop Workspace`)

<table>
  <tr>
    <td align="center" width="50%">
      <img src="docs/screenshots/workspace-hub.png" alt="Workspace Hub" />
      <br />
      <sub><strong>لوحة التحكم الزجاجية (Workspace Hub)</strong> — الساعة، المعالج، الذاكرة، البطارية، التخزين، الشبكة، الوسائط، الطقس، والتحكم السريع</sub>
    </td>
    <td align="center" width="50%">
      <img src="docs/screenshots/desktop-workspace.png" alt="Desktop Workspace" />
      <br />
      <sub><strong>سطح المكتب المنظّم (Desktop Mode)</strong> — توزيع متوازن للويدجتات، المجلدات الذكية، وشريط Dock العائم</sub>
    </td>
  </tr>
  <tr>
    <td align="center" width="50%">
      <img src="docs/screenshots/app-switcher.png" alt="Circular App Switcher" />
      <br />
      <sub><strong>مبدّل النوافذ الدائري (<code>Ctrl + Tab</code>)</strong> — مدار زجاجي سلس للتنقل بين النوافذ بالضغط المتكرر أو الأسهم</sub>
    </td>
    <td align="center" width="50%">
      <img src="docs/screenshots/customize-studio.png" alt="Customize Studio" />
      <br />
      <sub><strong>ساحة التصميم التفاعلية (Grid Designer)</strong> — ترتيب الويدجتات والمجلدات بدقة على شبكة سطح المكتب مع حفظ القوالب</sub>
    </td>
  </tr>
  <tr>
    <td align="center" width="50%">
      <img src="docs/screenshots/keybinds-view.png" alt="Global Keybinds" />
      <br />
      <sub><strong>اختصارات الكيبورد والماوس الشاملة</strong> — تخصيص أزرار الماوس الجانبية والوسطى والكيبورد للتحكم بالمايك والوسائط واليوتيوب</sub>
    </td>
    <td align="center" width="50%">
      <img src="docs/screenshots/settings-studio.png" alt="Settings Studio" />
      <br />
      <sub><strong>استوديو الثيمات والإعدادات</strong> — اللغة (العربية / English)، الشفافية، ألوان الإضاءة، التحديث التلقائي، وإزالة التثبيت</sub>
    </td>
  </tr>
</table>

---

## 🚀 التحميل والتثبيت

تُبنى إصدارات **نسّق** بشكل مستقل تماماً (`Self-Contained + WindowsAppSDK Self-Contained`)، ولا تحتاج لتثبيت `.NET` أو أي حزم خارجية.

| طريقة التحميل | الملف | الوصف |
|---|---|---|
| **مثبّت ويندوز (مستحسن)** | [`NasseqSetup.exe`](https://github.com/AhmedKassab287/Nasseq/releases/latest) | واجهة تثبيت عصرية بتصميم نسّق، إنشاء اختصار سطح المكتب، خيار التشغيل مع الحاسوب، دعم التحديث مع حفظ الإعدادات، وتسجيل رسمي في التطبيقات المثبتة مع مزيل التثبيت `Uninstall.exe`. |
| **النسخة المحمولة (Portable)** | [`Nasseq-Portable-win-x64.zip`](https://github.com/AhmedKassab287/Nasseq/releases/latest) | فك الضغط وشغّل `Nasseq.exe` مباشرة من أي مجلد بدون تثبيت. |

---

## ✨ المميزات الرئيسية

* **تصميم زجاجي سائل حقيقي (`Liquid Glassmorphism`):**
  * ضبابية خلفية أصلية عبر `DesktopAcrylicController`، حواف ناعمة خالية من الإطارات المربعة للنظام، وحركات مائية بـ `Microsoft.UI.Composition` وخطوط **Changa** (للعربية) و**Zen Dots** (للإنجليزية والعدادات).
  * 3 ثيمات فورية (**Obsidian**, **Arctic**, **Alabaster**) + التحكم بنسبة الشفافية والضبابية (`GlassOpacity`) + لوحة ألوان إضاءة مخصصة + خلفيات زجاجية مدمجة متناسقة مع الثيم.
* **مبدّل النوافذ الدائري ومبدّل مشغّلات الوسائط:**
  * مبدّل نوافذ دائري (`Ctrl + Tab`) يلتف بسلاسة مع استمرار الضغط على `Ctrl` وتبديل البرنامج فور الترك.
  * مبدّل مشغّلات صوت وفيديو دائري (`Ctrl + Shift + S`) للتنقل المباشر بين **YouTube**, **Spotify**, المتصفحات ومشغّلات الوسائط مع ترك اليد للتبديل الفوري.
* **الـ Dock العائم (`Floating Dock`) والمجلدات الذكية (`Smart Folders`):**
  * شريط تطبيقات ديناميكي (كبسولة، Apple Dock، شريط جانبي، أو نمط نحيف) مع دعم الإخفاء الذكي عند حواف الشاشة وتغيير حجم الأيقونات.
  * مجلدات ذكية على سطح المكتب بـ 4 أنماط (`شبكة 2×2`، `بطاقة`، `دائرة`، `شريط`) تدعم السحب والإفلات المباشر للبرامج والملفات من سطح المكتب إلى داخل المجلد وفتحها بنقرة واحدة.
* **منظومة الويدجتات وساحة الشبكة التفاعلية:**
  * 11 ويدجت حي: **الساعة والتقويم الهجري/الميلادي**، **المعالج CPU**، **الذاكرة RAM**، **البطارية**، **التخزين**، **سرعة الشبكة الحية**، **الطقس والتوقعات**، **الوسائط الحالية**، **التحكم السريع (الصوت/Wi-Fi/Bluetooth/الإشعارات)**، **مؤقت التركيز (Pomodoro)**، **الحافظة السريعة (Clipboard)**، و**الشريط المصغر (Mini Pill)**.
  * إمكانية تثبيت أي ويدجت على سطح المكتب مباشرة في الطبقة الخلفية (تحت النوافذ المفتوحة فقط)، مع شبكة تصميم تفاعلية لمنع التداخل وحفظ القوالب المخصصة.
* **اختصارات كيبورد وماوس شاملة (`Global Keybinds`):**
  * تسجيل اختصارات عبر **أزرار الماوس الجانبية والوسطى** أو الكيبورد للعمل حتى أثناء الألعاب وDiscord وGoogle Meet: كتم المايك، كتم ورفع/خفض الصوت، التحكم بفيديو اليوتيوب في الخلفية دون فتح المتصفح (التالي، السابق، تقديم/إرجاع 10 ثوانٍ، ملء الشاشة)، أو إظهار/إخفاء كل ويدجت بضغطة زر.
* **تخصيص شاشة القفل (`StandBy` و`Win+L`) وشريط المهام:**
  * وضع استراحة زجاجي كامل الشاشة (`StandBy`) ومزامنة تلقائية للويدجتات والطقس مع خلفية شاشة القفل في ويندوز.
  * تخصيص شريط مهام ويندوز (شفاف، ضبابي Blur، إخفاء تلقائي، ومزامنة اللون مع الثيم).
* **تحديث تلقائي مدمج + أداة إزالة تثبيت كاملة:**
  * فحص تلقائي لآخر إصدار عبر **GitHub Releases** أو **Microsoft Store**، تنزيل وتحديث في نفس المكان دون مسح إعداداتك ثم إعادة التشغيل بضغطة واحدة.
  * زر إزالة التثبيت من داخل الإعدادات (`Uninstall Nasseq`) مع خيار حفظ الإعدادات أو الحذف الكامل، بالإضافة إلى الإزالة القياسية من تطبيقات ويندوز (`Uninstall.exe`).

---

## ⌨️ الاختصارات الافتراضية

| الاختصار | الوظيفة |
|---|---|
| `Ctrl + Tab` / `Shift + Ctrl + Tab` | فتح مبدّل النوافذ الدائري والتنقل للأمام / للخلف |
| `Ctrl + Space` | إظهار أو إخفاء واجهة نسّق الرئيسية (`Workspace Hub`) |
| `Ctrl + Shift + S` | فتح مبدّل مشغّلات الصوت والفيديو (`YouTube` / `Spotify` / المتصفحات) |
| `Ctrl + Shift + M` | كتم / فتح المايكروفون فوراً مع إشعار زجاجي (`OSD`) |
| `Ctrl + Shift + V` | كتم / تشغيل صوت النظام |
| `Ctrl + Shift + P` | تشغيل / إيقاف الوسائط |
| `Ctrl + Right` / `Ctrl + Left` | المقطع أو الفيديو التالي / السابق |
| `Ctrl + Alt + W` | إظهار / إخفاء جميع ويدجتات سطح المكتب |
| `Ctrl + Shift + Q` | تشغيل شاشة السكون الزجاجية (`StandBy Mode`) |

---

## 🛠️ البناء من المصدر (Build from Source)

المتطلبات: **Windows 10/11 SDK** و **.NET 10 SDK**.

```powershell
# بناء الحزمة المحمولة والمثبّت بالكامل:
.\build_release.ps1
```

أو لنشر التطبيق المحمول مباشرة:

```powershell
dotnet publish .\WinUI.csproj -c Release -p:Platform=x64 -o .\bin\portable
```

**وسائط التشغيل المتاحة (`CLI Flags`):**
* تشغيل عادي: فتح واجهة `Workspace Hub`.
* `--tray`: التشغيل في الخلفية بجانب الساعة مباشرة.
* `--show` / `--switcher`: فتح مبدّل النوافذ الدائري فوراً.
* `--customize` / `--shortcuts` / `--studio`: فتح التبويب المطلوب مباشرة.
* `--setup-desktop`: تفعيل وتوزيع الويدجتات على سطح المكتب تلقائياً.
* `--standby`: تشغيل شاشة السكون الزجاجية.
* `--uninstall`: فتح نافذة إزالة التثبيت.

---

## 📁 هيكل المشروع

```text
├── App.xaml(.cs)                 # نقطة الانطلاق، التكامل بين النوافذ، IPC، ووضع الخلفية
├── WinUI.csproj                  # إعدادات النشر المستقل وتقليص الحزم غير المستخدمة
├── build_release.ps1             # سكريبت بناء النسخة المحمولة + المثبّت NasseqSetup.exe
├── Core/                         # المنطق الأساسي: NativeMethods، الاختصارات، الوسائط، الطقس، المجلدات، التحديث والإزالة
├── Theming/                      # نظام الثيمات الزجاجية + DesktopAcrylicController + الخطوط والتعريب
├── Controls/                     # عناصر زجاجية مخصصة: GlassCard، GlassPillButton، VectorIcons، MotionHelper
├── Widgets/                      # الـ 11 ويدجت + شريط DockBar
├── Windows/                      # DashboardWindow، CustomizeTab، GridDesigner، Switcher، MediaSwitcher، FloatingDock، SmartFolders، StandBy
├── Installer/                    # مشروع المثبّت المفرد NasseqSetup.csproj وUninstall.exe
└── Assets/Branding & Fonts/      # الشعار الرسمي، الأيقونات، وخطوط Changa وZen Dots
```

---

## 📖 English Overview

**Nasseq** is a lightweight, self-contained **WinUI 3 & .NET 10** desktop customization suite for Windows 11 built around native `DesktopAcrylicController` glassmorphism and `Microsoft.UI.Composition` fluid physics:

* **Circular `Ctrl + Tab` Window Switcher & Media Switcher:** Smooth radial orb navigation for open windows and active audio/video players (`YouTube`, `Spotify`, browsers).
* **11 Live Desktop Widgets & Interactive Grid Designer:** Pin Clock/Calendar, CPU, RAM Matrix, Battery, Storage, Network Speed, Weather, Quick Controls, Focus Timer, Clipboard, and Now Playing to your desktop layer with collision-free grid snapping and saved custom layouts.
* **Smart Folders & Floating Dock:** Drag-and-drop apps directly from Desktop into glass smart folders (`2x2`, `Card`, `Orb`, `Strip`) and customize an edge-aware Floating Dock.
* **Global Keyboard & Mouse Keybinds:** Bind side/middle mouse buttons or keyboard combos to mute mic/audio, control YouTube playback in the background, toggle individual widgets, or enter **StandBy Mode**.
* **Zero Prerequisites + Built-In Updater & Uninstaller:** Self-contained single installer (`NasseqSetup.exe`) and portable build with GitHub/Store in-place updates and one-click clean removal inside Settings.

---

<div align="center">
  <p>
    صُنع بواسطة <a href="https://akass.dev"><strong>أحمد قصاب (AKASS)</strong></a> · جميع الحقوق محفوظة © 2026
    <br />
    Built by <a href="https://akass.dev"><strong>Ahmed Kassab (AKASS)</strong></a> · <a href="https://github.com/AhmedKassab287/Nasseq">GitHub</a>
  </p>
</div>
