using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace HamrahSchool.Desktop.ViewModels;

public partial class UserManagementViewModel : ViewModelBase
{
    private readonly HttpClient _httpClient;
    private int _requestVersion;

    public ObservableCollection<UserItemViewModel> Users { get; } = new();

    [ObservableProperty] private string searchText = string.Empty;
    [ObservableProperty] private string userName = string.Empty;
    [ObservableProperty] private string email = string.Empty;
    [ObservableProperty] private string phoneNumber = string.Empty;
    [ObservableProperty] private string password = string.Empty;
    [ObservableProperty] private string newPassword = string.Empty;
    [ObservableProperty] private UserItemViewModel? selectedUser;
    [ObservableProperty] private bool isLoading;
    [ObservableProperty] private bool isSaving;
    [ObservableProperty] private bool isCreating;
    [ObservableProperty] private string statusMessage = string.Empty;
    [ObservableProperty] private string errorMessage = string.Empty;

    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);
    public bool HasStatus => !string.IsNullOrWhiteSpace(StatusMessage);
    public bool HasSelectedUser => SelectedUser is not null;

    public UserManagementViewModel(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    partial void OnErrorMessageChanged(string value)
        => OnPropertyChanged(nameof(HasError));

    partial void OnStatusMessageChanged(string value)
        => OnPropertyChanged(nameof(HasStatus));

    partial void OnSelectedUserChanged(UserItemViewModel? value)
    {
        OnPropertyChanged(nameof(HasSelectedUser));

        if (value is null)
            return;

        UserName = value.UserName;
        Email = value.Email ?? string.Empty;
        PhoneNumber = value.PhoneNumber ?? string.Empty;
        Password = string.Empty;
        NewPassword = string.Empty;
        IsCreating = false;
    }

    partial void OnSearchTextChanged(string value)
    {
        _ = SearchAsync();
    }

    [RelayCommand]
    private async Task LoadAsync()
    {
        await SearchAsync();
    }

    [RelayCommand]
    private async Task SearchAsync()
    {
        var requestVersion = ++_requestVersion;

        IsLoading = true;
        ErrorMessage = string.Empty;
        StatusMessage = string.Empty;

        try
        {
            var search = Uri.EscapeDataString(SearchText.Trim());
            var result = await _httpClient.GetFromJsonAsync<List<UserApiResponse>>(
                $"api/users?search={search}");

            if (requestVersion != _requestVersion)
                return;

            Users.Clear();

            foreach (var user in result ?? new List<UserApiResponse>())
            {
                Users.Add(new UserItemViewModel(
                    user.Id,
                    user.UserName,
                    user.Email,
                    user.PhoneNumber,
                    user.IsActive,
                    user.EmailConfirmed,
                    user.PhoneNumberConfirmed));
            }

            if (SelectedUser is not null)
            {
                SelectedUser = Users.FirstOrDefault(
                    x => x.Id == SelectedUser.Id);
            }
        }
        catch (HttpRequestException)
        {
            if (requestVersion == _requestVersion)
                ErrorMessage = "ارتباط با سرور برقرار نشد.";
        }
        catch (TaskCanceledException)
        {
            if (requestVersion == _requestVersion)
                ErrorMessage = "زمان دریافت اطلاعات به پایان رسید.";
        }
        catch (Exception)
        {
            if (requestVersion == _requestVersion)
                ErrorMessage = "در دریافت فهرست کاربران خطای غیرمنتظره رخ داد.";
        }
        finally
        {
            if (requestVersion == _requestVersion)
                IsLoading = false;
        }
    }

    [RelayCommand]
    private void SelectUser(UserItemViewModel user)
    {
        if (user is null)
            return;

        SelectedUser = user;
        ErrorMessage = string.Empty;
        StatusMessage = $"حساب کاربری «{user.UserName}» برای ویرایش انتخاب شد.";
    }

    [RelayCommand]
    private void StartCreate()
    {
        SelectedUser = null;
        UserName = string.Empty;
        Email = string.Empty;
        PhoneNumber = string.Empty;
        Password = string.Empty;
        NewPassword = string.Empty;
        IsCreating = true;
        ErrorMessage = string.Empty;
        StatusMessage = "اطلاعات حساب کاربری جدید را وارد کنید.";
    }

    [RelayCommand]
    private void CancelEdit()
    {
        IsCreating = false;
        SelectedUser = null;
        UserName = string.Empty;
        Email = string.Empty;
        PhoneNumber = string.Empty;
        Password = string.Empty;
        NewPassword = string.Empty;
        ErrorMessage = string.Empty;
        StatusMessage = string.Empty;
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        if (IsSaving)
            return;

        if (string.IsNullOrWhiteSpace(UserName))
        {
            ErrorMessage = "نام کاربری الزامی است.";
            return;
        }

        if (IsCreating && string.IsNullOrWhiteSpace(Password))
        {
            ErrorMessage = "رمز عبور حساب جدید را وارد کنید.";
            return;
        }

        IsSaving = true;
        ErrorMessage = string.Empty;
        StatusMessage = string.Empty;

        try
        {
            HttpResponseMessage response;

            if (IsCreating)
            {
                response = await _httpClient.PostAsJsonAsync(
                    "api/users",
                    new
                    {
                        UserName = UserName.Trim(),
                        Password,
                        Email = Normalize(Email),
                        PhoneNumber = Normalize(PhoneNumber)
                    });
            }
            else
            {
                if (SelectedUser is null)
                    return;

                response = await _httpClient.PutAsJsonAsync(
                    $"api/users/{SelectedUser.Id}",
                    new
                    {
                        UserName = UserName.Trim(),
                        Email = Normalize(Email),
                        PhoneNumber = Normalize(PhoneNumber)
                    });
            }

            using (response)
            {
                if (!response.IsSuccessStatusCode)
                {
                    ErrorMessage = await ReadErrorAsync(response);
                    return;
                }
            }

            IsCreating = false;
            Password = string.Empty;
            NewPassword = string.Empty;

            await SearchAsync();

            StatusMessage = "اطلاعات حساب کاربری با موفقیت ذخیره شد.";
        }
        catch (HttpRequestException)
        {
            ErrorMessage = "ارتباط با سرور برقرار نشد.";
        }
        catch (TaskCanceledException)
        {
            ErrorMessage = "زمان انتظار برای پاسخ سرور به پایان رسید.";
        }
        catch (Exception)
        {
            ErrorMessage = "ذخیره اطلاعات با خطای غیرمنتظره روبه‌رو شد.";
        }
        finally
        {
            IsSaving = false;
        }
    }

    [RelayCommand]
    private async Task ToggleStatusAsync()
    {
        if (SelectedUser is null || IsSaving)
            return;

        IsSaving = true;
        ErrorMessage = string.Empty;
        StatusMessage = string.Empty;

        try
        {
            using var response = await _httpClient.PatchAsJsonAsync(
                $"api/users/{SelectedUser.Id}/status",
                new { IsActive = !SelectedUser.IsActive });

            if (!response.IsSuccessStatusCode)
            {
                ErrorMessage = await ReadErrorAsync(response);
                return;
            }

            await SearchAsync();
            StatusMessage = "وضعیت حساب کاربری تغییر کرد.";
        }
        catch (HttpRequestException)
        {
            ErrorMessage = "ارتباط با سرور برقرار نشد.";
        }
        catch (Exception)
        {
            ErrorMessage = "تغییر وضعیت حساب انجام نشد.";
        }
        finally
        {
            IsSaving = false;
        }
    }

    [RelayCommand]
    private async Task ResetPasswordAsync()
    {
        if (SelectedUser is null || IsSaving)
            return;

        if (string.IsNullOrWhiteSpace(NewPassword))
        {
            ErrorMessage = "رمز عبور جدید را وارد کنید.";
            return;
        }

        IsSaving = true;
        ErrorMessage = string.Empty;
        StatusMessage = string.Empty;

        try
        {
            using var response = await _httpClient.PostAsJsonAsync(
                $"api/users/{SelectedUser.Id}/reset-password",
                new { NewPassword });

            if (!response.IsSuccessStatusCode)
            {
                ErrorMessage = await ReadErrorAsync(response);
                return;
            }

            NewPassword = string.Empty;
            StatusMessage = "رمز عبور با موفقیت بازنشانی شد.";
        }
        catch (HttpRequestException)
        {
            ErrorMessage = "ارتباط با سرور برقرار نشد.";
        }
        catch (Exception)
        {
            ErrorMessage = "بازنشانی رمز عبور انجام نشد.";
        }
        finally
        {
            IsSaving = false;
        }
    }

    private static string? Normalize(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static async Task<string> ReadErrorAsync(
        HttpResponseMessage response)
    {
        if (response.StatusCode == HttpStatusCode.Forbidden)
            return "شما صلاحیت مدیریت حساب‌های کاربری را ندارید.";

        if (response.StatusCode == HttpStatusCode.Unauthorized)
            return "نشست ورود معتبر نیست. دوباره وارد سیستم شوید.";

        try
        {
            var content = await response.Content.ReadAsStringAsync();
            using var document = JsonDocument.Parse(content);

            if (document.RootElement.TryGetProperty(
                    "message", out var message))
                return message.GetString() ?? "عملیات انجام نشد.";

            if (document.RootElement.TryGetProperty(
                    "title", out var title))
                return title.GetString() ?? "عملیات انجام نشد.";
        }
        catch
        {
            // Use the generic message below.
        }

        return $"عملیات انجام نشد. کد پاسخ سرور: {(int)response.StatusCode}";
    }

    private sealed class UserApiResponse
    {
        public Guid Id { get; set; }
        public string UserName { get; set; } = string.Empty;
        public string? Email { get; set; }
        public string? PhoneNumber { get; set; }
        public bool IsActive { get; set; }
        public bool EmailConfirmed { get; set; }
        public bool PhoneNumberConfirmed { get; set; }
    }
}

public sealed class UserItemViewModel
{
    public Guid Id { get; }
    public string UserName { get; }
    public string? Email { get; }
    public string? PhoneNumber { get; }
    public bool IsActive { get; }
    public bool EmailConfirmed { get; }
    public bool PhoneNumberConfirmed { get; }

    public string StatusText => IsActive ? "فعال" : "غیرفعال";

    public UserItemViewModel(
        Guid id,
        string userName,
        string? email,
        string? phoneNumber,
        bool isActive,
        bool emailConfirmed,
        bool phoneNumberConfirmed)
    {
        Id = id;
        UserName = userName;
        Email = email;
        PhoneNumber = phoneNumber;
        IsActive = isActive;
        EmailConfirmed = emailConfirmed;
        PhoneNumberConfirmed = phoneNumberConfirmed;
    }
}
