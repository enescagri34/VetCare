
using System.ComponentModel.DataAnnotations;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.WebUtilities;
using VetCare.Data;
using VetCare.Models;
using ApplicationUser = VetCare.Models.ApplicationUser;

namespace VetCare.Areas.Identity.Pages.Account;

[AllowAnonymous]
public class RegisterModel : PageModel
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly ILogger<RegisterModel> _logger;
    private readonly IEmailSender _emailSender;
    private readonly IWebHostEnvironment _environment;
    private readonly ApplicationDbContext _context;

    public RegisterModel(
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        ILogger<RegisterModel> logger,
        IEmailSender emailSender,
        IWebHostEnvironment environment,
        ApplicationDbContext context)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _logger = logger;
        _emailSender = emailSender;
        _environment = environment;
        _context = context;
    }

    [BindProperty]
    public InputModel Input { get; set; } = new();

    public string? ReturnUrl { get; set; }

    public class InputModel
    {
        [Required(ErrorMessage = "Ad alanı zorunludur.")]
        [StringLength(50)]
        [Display(Name = "Ad")]
        public string FirstName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Soyad alanı zorunludur.")]
        [StringLength(50)]
        [Display(Name = "Soyad")]
        public string LastName { get; set; } = string.Empty;

        [Required(ErrorMessage = "E-posta adresi zorunludur.")]
        [EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi giriniz.")]
        [StringLength(256)]
        [Display(Name = "E-posta")]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Şifre alanı zorunludur.")]
        [StringLength(100, MinimumLength = 8,
            ErrorMessage = "Şifre 8 ile 100 karakter arasında olmalıdır.")]
        [DataType(DataType.Password)]
        [Display(Name = "Şifre")]
        public string Password { get; set; } = string.Empty;

        [Required(ErrorMessage = "Şifrenizi tekrar giriniz.")]
        [DataType(DataType.Password)]
        [Display(Name = "Şifre Tekrar")]
        [Compare(nameof(Password),
            ErrorMessage = "Şifreler eşleşmiyor.")]
        public string ConfirmPassword { get; set; } = string.Empty;
    }

    public void OnGet(string? returnUrl = null)
    {
        ReturnUrl = Url.IsLocalUrl(returnUrl)
            ? returnUrl
            : Url.Content("~/");
    }

    public async Task<IActionResult> OnPostAsync(
        string? returnUrl = null)
    {
        returnUrl = Url.IsLocalUrl(returnUrl)
            ? returnUrl!
            : Url.Content("~/");

        ReturnUrl = returnUrl;

        if (!ModelState.IsValid)
            return Page();

        var user = new ApplicationUser
        {
            FirstName = Input.FirstName.Trim(),
            LastName = Input.LastName.Trim(),
            UserName = Input.Email.Trim(),
            Email = Input.Email.Trim(),
            CreatedAt = DateTime.UtcNow,

            // Sadece geliştirme ortamında otomatik onay
            EmailConfirmed = _environment.IsDevelopment()
        };

        // Kullanıcı oluşturma ve rol atama tek işlem olsun.
        await using var transaction =
            await _context.Database.BeginTransactionAsync();

        var result = await _userManager.CreateAsync(
            user, Input.Password);

        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(
                    string.Empty, error.Description);
            }

            return Page();
        }

        // Yeni kullanıcıya otomatik Member rolü ver.
        var roleResult = await _userManager.AddToRoleAsync(
            user, RoleNames.Member);

        if (!roleResult.Succeeded)
        {
            foreach (var error in roleResult.Errors)
            {
                ModelState.AddModelError(
                    string.Empty, error.Description);
            }

            return Page();
        }

        await transaction.CommitAsync();

        _logger.LogInformation(
            "Yeni bir Member hesabı oluşturuldu.");

        // E-posta gönderimi gerektirmeyen yerel test ortamı
        if (_environment.IsDevelopment())
        {
            await _signInManager.SignInAsync(
                user, isPersistent: false);

            return LocalRedirect(returnUrl);
        }

        // Gerçek ortam için e-posta doğrulaması
        var userId = await _userManager.GetUserIdAsync(user);

        var code = await _userManager
            .GenerateEmailConfirmationTokenAsync(user);

        code = WebEncoders.Base64UrlEncode(
            Encoding.UTF8.GetBytes(code));

        var callbackUrl = Url.Page(
            "/Account/ConfirmEmail",
            pageHandler: null,
            values: new
            {
                area = "Identity",
                userId,
                code,
                returnUrl
            },
            protocol: Request.Scheme)!;

        await _emailSender.SendEmailAsync(
            user.Email!,
            "VetCare - E-posta Doğrulama",
            $"Hesabınızı doğrulamak için " +
            $"<a href='{HtmlEncoder.Default.Encode(callbackUrl)}'>" +
            $"buraya tıklayın</a>.");

        return RedirectToPage(
            "RegisterConfirmation",
            new { email = user.Email, returnUrl });
    }
}
