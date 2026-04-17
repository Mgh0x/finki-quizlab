using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using StudyForgeAI.Models;
using StudyForgeAI.Services;
using StudyForgeAI.Services.Auth;
using StudyForgeAI.Services.Email;
using StudyForgeAI.ViewModels;

namespace StudyForgeAI.Controllers;

public sealed class AccountController(
    IUserAccountService userAccountService,
    ICurrentUserService currentUserService,
    ITransactionalEmailService transactionalEmailService,
    IOptions<EmailOptions> emailOptions,
    ILogger<AccountController> logger) : Controller
{
    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToLocal(returnUrl);
        }

        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [HttpGet]
    public IActionResult ForgotPassword()
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToAction(nameof(Overview));
        }

        return View(new ForgotPasswordViewModel());
    }

    [ValidateAntiForgeryToken]
    [HttpPost]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordViewModel viewModel, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return View(viewModel);
        }

        var user = await userAccountService.GetByEmailAsync(viewModel.Email, cancellationToken);
        var token = await userAccountService.CreatePasswordResetTokenAsync(viewModel.Email, cancellationToken);
        var resetLink = token is null
            ? null
            : Url.Action(nameof(ResetPassword), "Account", new { token }, Request.Scheme);

        var emailSent = false;
        if (user is not null && !string.IsNullOrWhiteSpace(resetLink))
        {
            var sendResult = await transactionalEmailService.SendPasswordResetEmailAsync(
                user.Email,
                user.FullName,
                resetLink,
                cancellationToken);

            emailSent = sendResult.Success;
            if (!sendResult.Success)
            {
                logger.LogWarning("Password reset email could not be sent for {Email}: {Error}", user.Email, sendResult.ErrorMessage);
            }
        }

        var allowFallbackLink = emailOptions.Value.AllowDevelopmentLinkFallback && HttpContext.RequestServices.GetRequiredService<IWebHostEnvironment>().IsDevelopment();
        ViewData["ResetLink"] = allowFallbackLink ? resetLink : null;
        ViewData["RequestAccepted"] = true;
        ViewData["EmailSent"] = emailSent;
        return View(viewModel);
    }

    [ValidateAntiForgeryToken]
    [HttpPost]
    public async Task<IActionResult> Login(LoginViewModel viewModel, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return View(viewModel);
        }

        var result = await userAccountService.AuthenticateAsync(viewModel.Email, viewModel.Password, cancellationToken);
        if (!result.Success || result.User is null)
        {
            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Incorrect email or password.");
            return View(viewModel);
        }

        await SignInUserAsync(result.User, viewModel.RememberMe, cancellationToken);

        TempData["ToastMessage"] = "Welcome back.";
        TempData["ToastType"] = "success";
        return RedirectToLocal(viewModel.ReturnUrl);
    }

    [HttpGet]
    public IActionResult Register(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToLocal(returnUrl);
        }

        return View(new RegisterViewModel { ReturnUrl = returnUrl });
    }

    [HttpGet]
    public IActionResult ResetPassword(string token)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return RedirectToAction(nameof(ForgotPassword));
        }

        return View(new ResetPasswordViewModel { Token = token });
    }

    [ValidateAntiForgeryToken]
    [HttpPost]
    public async Task<IActionResult> ResetPassword(ResetPasswordViewModel viewModel, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return View(viewModel);
        }

        var result = await userAccountService.ResetPasswordAsync(viewModel.Token, viewModel.NewPassword, cancellationToken);
        if (!result.Success)
        {
            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "The password could not be reset.");
            return View(viewModel);
        }

        TempData["ToastMessage"] = "Your password has been updated. You can sign in now.";
        TempData["ToastType"] = "success";
        return RedirectToAction(nameof(Login));
    }

    [ValidateAntiForgeryToken]
    [HttpPost]
    public async Task<IActionResult> Register(RegisterViewModel viewModel, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return View(viewModel);
        }

        var result = await userAccountService.RegisterAsync(
            viewModel.FullName,
            viewModel.Email,
            viewModel.Password,
            cancellationToken);

        if (!result.Success || result.User is null)
        {
            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "The account could not be created.");
            return View(viewModel);
        }

        logger.LogInformation("Created a new user account for {Email}.", viewModel.Email);

        await SignInUserAsync(result.User, true, cancellationToken);

        TempData["ToastMessage"] = "Your account is ready.";
        TempData["ToastType"] = "success";
        return RedirectToLocal(viewModel.ReturnUrl);
    }

    [ValidateAntiForgeryToken]
    [HttpPost]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        TempData["ToastMessage"] = "You have been signed out.";
        TempData["ToastType"] = "success";
        return RedirectToAction("Index", "Home");
    }

    [HttpGet]
    public async Task<IActionResult> Overview([FromServices] IQuizRepositoryService quizRepositoryService, CancellationToken cancellationToken)
    {
        if (User.Identity?.IsAuthenticated != true)
        {
            return RedirectToAction(nameof(Login), new { returnUrl = Url.Action(nameof(Overview), "Account") });
        }

        var overview = await quizRepositoryService.GetAccountOverviewAsync(cancellationToken);
        if (overview is null)
        {
            return RedirectToAction(nameof(Login));
        }

        return View(overview);
    }

    [HttpGet]
    public async Task<IActionResult> EditProfile(CancellationToken cancellationToken)
    {
        if (currentUserService.UserId is null)
        {
            return RedirectToAction(nameof(Login));
        }

        var user = await userAccountService.GetByIdAsync(currentUserService.UserId.Value, cancellationToken);
        if (user is null)
        {
            return RedirectToAction(nameof(Login));
        }

        return View(new EditProfileViewModel
        {
            FullName = user.FullName,
            Email = user.Email.ToLowerInvariant()
        });
    }

    [ValidateAntiForgeryToken]
    [HttpPost]
    public async Task<IActionResult> EditProfile(EditProfileViewModel viewModel, CancellationToken cancellationToken)
    {
        if (currentUserService.UserId is null)
        {
            return RedirectToAction(nameof(Login));
        }

        if (!ModelState.IsValid)
        {
            return View(viewModel);
        }

        var result = await userAccountService.UpdateProfileAsync(
            currentUserService.UserId.Value,
            viewModel.FullName,
            viewModel.Email,
            cancellationToken);

        if (!result.Success)
        {
            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "The profile could not be updated.");
            return View(viewModel);
        }

        var refreshedUser = await userAccountService.GetByIdAsync(currentUserService.UserId.Value, cancellationToken);
        if (refreshedUser is not null)
        {
            await SignInUserAsync(refreshedUser, true, cancellationToken);
        }

        TempData["ToastMessage"] = "Your profile has been updated.";
        TempData["ToastType"] = "success";
        return RedirectToAction(nameof(Overview));
    }

    [HttpGet]
    public IActionResult ChangePassword()
    {
        if (currentUserService.UserId is null)
        {
            return RedirectToAction(nameof(Login));
        }

        return View(new ChangePasswordViewModel());
    }

    [ValidateAntiForgeryToken]
    [HttpPost]
    public async Task<IActionResult> ChangePassword(ChangePasswordViewModel viewModel, CancellationToken cancellationToken)
    {
        if (currentUserService.UserId is null)
        {
            return RedirectToAction(nameof(Login));
        }

        if (!ModelState.IsValid)
        {
            return View(viewModel);
        }

        var result = await userAccountService.ChangePasswordAsync(
            currentUserService.UserId.Value,
            viewModel.CurrentPassword,
            viewModel.NewPassword,
            cancellationToken);

        if (!result.Success)
        {
            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "The password could not be changed.");
            return View(viewModel);
        }

        var refreshedUser = await userAccountService.GetByIdAsync(currentUserService.UserId.Value, cancellationToken);
        if (refreshedUser is not null)
        {
            await SignInUserAsync(refreshedUser, true, cancellationToken);
        }

        TempData["ToastMessage"] = "Your password has been changed.";
        TempData["ToastType"] = "success";
        return RedirectToAction(nameof(Overview));
    }

    private async Task SignInUserAsync(AppUser user, bool rememberMe, CancellationToken cancellationToken)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.FullName),
            new(ClaimTypes.Email, user.Email)
        };

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        var principal = new ClaimsPrincipal(identity);

        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            principal,
            new AuthenticationProperties
            {
                IsPersistent = rememberMe,
                AllowRefresh = true,
                ExpiresUtc = DateTimeOffset.UtcNow.AddDays(rememberMe ? 14 : 1)
            });
    }

    private IActionResult RedirectToLocal(string? returnUrl)
    {
        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
        {
            return Redirect(returnUrl);
        }

        return RedirectToAction("Index", "Home");
    }
}
