using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OnlineSchool.Models;
using OnlineSchool.Services;

namespace OnlineSchool.ViewModels;

public partial class MainViewModel : ViewModelBase
{
    [ObservableProperty] private string email = "student@onlineschool.ru";
    [ObservableProperty] private string password = "Demo123!";
    [ObservableProperty] private string fullName = "";
    [ObservableProperty] private string statusMessage = "";
    [ObservableProperty] private string searchText = "";
    [ObservableProperty] private string userSearchText = "";
    [ObservableProperty] private string selectedCategory = "Все категории";
    [ObservableProperty] private string section = "Главная";
    [ObservableProperty] private string courseTitle = "";
    [ObservableProperty] private string courseDescription = "";
    [ObservableProperty] private string courseCategory = "Разработка";
    [ObservableProperty] private string lessonTitle = "";
    [ObservableProperty] private string lessonDescription = "";
    [ObservableProperty] private string lessonContent = "";
    [ObservableProperty] private string userNameInput = "";
    [ObservableProperty] private string userEmailInput = "";
    [ObservableProperty] private string userPasswordInput = "";
    [ObservableProperty] private string userRoleInput = "Ученик";
    [ObservableProperty] private string courseProgressText = "";
    [ObservableProperty] private int lessonOrder;
    [ObservableProperty] private int courseCount;
    [ObservableProperty] private int lessonCount;
    [ObservableProperty] private int studentProgress;
    [ObservableProperty] private int userCount;
    [ObservableProperty] private int teacherCount;
    [ObservableProperty] private int studentCount;
    [ObservableProperty] private int teacherStudentCount;
    [ObservableProperty] private bool isRegistering;
    [ObservableProperty] private bool isBusy;
    [ObservableProperty] private bool confirmDelete;
    [ObservableProperty] private bool confirmUserDelete;
    [ObservableProperty] private bool confirmLessonDelete;
    [ObservableProperty] private Course? selectedCourse;
    [ObservableProperty] private Lesson? selectedLesson;
    [ObservableProperty] private User? selectedUser;
    [ObservableProperty] private User? pendingDeleteUser;
    [ObservableProperty] private Lesson? pendingDeleteLesson;

    public ObservableCollection<Course> Courses { get; } = [];
    public ObservableCollection<Course> VisibleCourses { get; } = [];
    public ObservableCollection<Course> MyCourses { get; } = [];
    public ObservableCollection<Lesson> SelectedLessons { get; } = [];
    public ObservableCollection<User> Users { get; } = [];
    public ObservableCollection<User> VisibleUsers { get; } = [];
    public ObservableCollection<string> Categories { get; } = ["Все категории"];
    public ObservableCollection<string> UserRoles { get; } = ["Ученик", "Преподаватель", "Администратор"];
    public ObservableCollection<string> RecentActivities { get; } = [];
    public ObservableCollection<string> TeacherProgress { get; } = [];

    private readonly AuthenticationService authentication;
    private readonly CourseService courseService;
    private readonly LearningService learningService;
    private readonly UserService userService;
    private readonly ProfileService profileService;
    private readonly StatisticsService statisticsService;
    private User? CurrentUser { get; set; }

    public bool IsAuthenticated => CurrentUser is not null;
    public bool IsDashboard => Section == "Главная";
    public bool IsCatalog => Section == "Каталог";
    public bool IsMyCourses => Section == "Мои курсы";
    public bool IsCourseDetails => Section == "Курс";
    public bool IsNewCourse => Section == "Новый курс";
    public bool IsProfile => Section == "Профиль";
    public bool IsAdmin => Section == "Управление" && CurrentUser?.Role == UserRole.Administrator;
    public bool IsTeacher => CurrentUser?.Role == UserRole.Teacher;
    public bool IsStudent => CurrentUser?.Role == UserRole.Student;
    public bool CanManageCourse => CurrentUser?.Role == UserRole.Administrator ||
        (CurrentUser?.Role == UserRole.Teacher && SelectedCourse?.TeacherId == CurrentUser.Id);
    public bool HasCourses => Courses.Count > 0;
    public bool HasSearchResults => VisibleCourses.Count > 0;
    public bool HasMyCourses => MyCourses.Count > 0;
    public bool HasUsers => VisibleUsers.Count > 0;
    public bool HasActivities => RecentActivities.Count > 0;
    public bool HasTeacherProgress => TeacherProgress.Count > 0;
    public bool HasLessons => SelectedLessons.Count > 0;
    public bool HasStatusMessage => !string.IsNullOrWhiteSpace(StatusMessage);
    public string UserDisplay => CurrentUser?.FullName ?? "Гость";
    public string UserInitial => string.IsNullOrWhiteSpace(CurrentUser?.FullName) ? "OS" :
        string.Concat(CurrentUser.FullName.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(x => x[0]));
    public string RoleDisplay => CurrentUser?.Role switch
    {
        UserRole.Administrator => "Администратор",
        UserRole.Teacher => "Преподаватель",
        UserRole.Student => "Ученик",
        _ => ""
    };
    public string LoginActionText => IsRegistering ? "Создать аккаунт" : "Войти в кабинет";
    public string LoginToggleText => IsRegistering ? "Уже есть аккаунт? Войти" : "Создать аккаунт";
    public string Greeting => $"Здравствуйте, {CurrentUser?.FullName.Split(' ').FirstOrDefault()}!";
    public string ProgressText => $"{StudentProgress}%";
    public string LearningMetricTitle => CurrentUser?.Role switch
    {
        UserRole.Student => "Прогресс",
        UserRole.Teacher => "Ученики",
        UserRole.Administrator => "Пользователи",
        _ => "Статистика"
    };
    public string LearningMetricValue => CurrentUser?.Role switch
    {
        UserRole.Student => $"{StudentProgress}%",
        UserRole.Teacher => TeacherStudentCount.ToString(),
        UserRole.Administrator => UserCount.ToString(),
        _ => "0"
    };
    public string LearningMetricFootnote => CurrentUser?.Role switch
    {
        UserRole.Student => "пройдено в курсах",
        UserRole.Teacher => "записаны на ваши курсы",
        UserRole.Administrator => $"{TeacherCount} преподавателей · {StudentCount} учеников",
        _ => ""
    };
    public string DatabaseLocation => Data.DatabaseFactory.DatabasePath;

    public MainViewModel(string? databasePath = null)
    {
        authentication = new AuthenticationService(databasePath);
        courseService = new CourseService(databasePath);
        learningService = new LearningService(databasePath);
        userService = new UserService(databasePath);
        profileService = new ProfileService(databasePath);
        statisticsService = new StatisticsService(databasePath);
    }

    partial void OnEmailChanged(string value) => StatusMessage = "";
    partial void OnStatusMessageChanged(string value) => OnPropertyChanged(nameof(HasStatusMessage));
    partial void OnSectionChanged(string value) => NotifyShell();
    partial void OnIsRegisteringChanged(bool value)
    {
        StatusMessage = "";
        OnPropertyChanged(nameof(LoginActionText));
        OnPropertyChanged(nameof(LoginToggleText));
    }
    partial void OnSelectedCourseChanged(Course? value)
    {
        SelectedLessons.Clear();
        TeacherProgress.Clear();
        SelectedLesson = null;
        LessonTitle = LessonDescription = LessonContent = "";
        LessonOrder = 0;
        if (value is not null)
            foreach (var lesson in value.Lessons.OrderBy(x => x.OrderNumber)) SelectedLessons.Add(lesson);
        OnPropertyChanged(nameof(CanManageCourse));
        OnPropertyChanged(nameof(HasCourses));
        OnPropertyChanged(nameof(HasTeacherProgress));
        OnPropertyChanged(nameof(HasLessons));
    }
    partial void OnSearchTextChanged(string value) => FilterCourses();
    partial void OnUserSearchTextChanged(string value) => FilterUsers();
    partial void OnSelectedCategoryChanged(string value) => FilterCourses();

    [RelayCommand]
    private void ToggleRegistration() => IsRegistering = !IsRegistering;

    [RelayCommand]
    private async Task AuthenticateAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        try
        {
            CurrentUser = IsRegistering
                ? await authentication.RegisterStudentAsync(FullName, Email, Password)
                : await authentication.LoginAsync(Email, Password);
            IsRegistering = false;
            StatusMessage = "";
            await ReloadAsync();
            Section = "Главная";
        }
        catch (Exception ex) { StatusMessage = FriendlyError(ex); }
        finally { IsBusy = false; NotifyShell(); }
    }

    [RelayCommand]
    private void SignOut()
    {
        CurrentUser = null;
        Courses.Clear(); VisibleCourses.Clear(); MyCourses.Clear(); Users.Clear(); VisibleUsers.Clear();
        RecentActivities.Clear(); TeacherProgress.Clear();
        StatusMessage = "";
        Section = "Главная";
        NotifyShell();
    }

    [RelayCommand] private void ShowDashboard() => Section = "Главная";
    [RelayCommand] private async Task ShowCatalogAsync() { Section = "Каталог"; await ReloadAsync(); }
    [RelayCommand] private async Task ShowMyCoursesAsync() { Section = "Мои курсы"; await ReloadAsync(); }
    [RelayCommand]
    private void ShowProfile()
    {
        Section = "Профиль";
        FullName = CurrentUser?.FullName ?? "";
        Email = CurrentUser?.Email ?? "";
    }
    [RelayCommand]
    private async Task ShowAdminAsync()
    {
        if (CurrentUser?.Role != UserRole.Administrator) return;
        Section = "Управление";
        await LoadUsersAsync();
    }

    [RelayCommand]
    private async Task OpenCourseAsync(Course? course)
    {
        if (course is null) return;
        SelectedCourse = Courses.FirstOrDefault(c => c.Id == course.Id);
        if (SelectedCourse is null) return;
        CourseTitle = SelectedCourse.Title;
        CourseDescription = SelectedCourse.Description;
        CourseCategory = SelectedCourse.Category;
        Section = "Курс";
        CourseProgressText = "";
        TeacherProgress.Clear();
        if (CurrentUser is null) return;
        try
        {
            if (CurrentUser.Role == UserRole.Student)
            {
                var enrolled = MyCourses.Any(c => c.Id == SelectedCourse.Id);
                CourseProgressText = enrolled
                    ? $"Прогресс курса: {await learningService.GetCourseProgressAsync(CurrentUser, SelectedCourse.Id)}%"
                    : "Запишитесь, чтобы отслеживать прогресс";
                var completed = await learningService.GetCompletedLessonIdsAsync(CurrentUser, SelectedCourse.Id);
                foreach (var lesson in SelectedLessons)
                {
                    lesson.IsCompleted = completed.Contains(lesson.Id);
                    lesson.CanCompleteForCurrentStudent = !lesson.IsCompleted;
                    lesson.ShowCompletedForCurrentStudent = lesson.IsCompleted;
                }
            }
            else if (CanManageCourse)
            {
                foreach (var item in await learningService.GetTeacherStudentsAsync(CurrentUser, SelectedCourse.Id)) TeacherProgress.Add(item);
                OnPropertyChanged(nameof(HasTeacherProgress));
            }
        }
        catch (Exception ex) { StatusMessage = FriendlyError(ex); }
    }

    [RelayCommand]
    private async Task EnrollAsync()
    {
        if (CurrentUser is null || SelectedCourse is null) return;
        try
        {
            var added = await learningService.EnrollAsync(CurrentUser, SelectedCourse.Id);
            StatusMessage = added ? "Вы записаны на курс." : "Вы уже записаны на этот курс.";
            await ReloadAsync();
            await OpenCourseAsync(SelectedCourse);
        }
        catch (Exception ex) { StatusMessage = FriendlyError(ex); }
    }

    [RelayCommand]
    private async Task CompleteLessonAsync(Lesson? lesson)
    {
        if (CurrentUser is null || SelectedCourse is null || lesson is null) return;
        try
        {
            var changed = await learningService.CompleteLessonAsync(CurrentUser, SelectedCourse.Id, lesson.Id);
            StatusMessage = changed ? "Урок отмечен как пройденный." : "Этот урок уже пройден.";
            await ReloadAsync();
            if (SelectedCourse is not null) await OpenCourseAsync(SelectedCourse);
        }
        catch (Exception ex) { StatusMessage = FriendlyError(ex); }
    }

    [RelayCommand]
    private async Task SaveCourseAsync()
    {
        if (CurrentUser is null) return;
        IsBusy = true;
        try
        {
            var id = await courseService.SaveCourseAsync(CurrentUser, SelectedCourse?.Id, CourseTitle,
                CourseDescription, CourseCategory);
            StatusMessage = "Курс сохранён.";
            await ReloadAsync();
            SelectedCourse = Courses.FirstOrDefault(c => c.Id == id);
            Section = "Курс";
        }
        catch (Exception ex) { StatusMessage = FriendlyError(ex); }
        finally { IsBusy = false; }
    }

    [RelayCommand]
    private void NewCourse()
    {
        if (CurrentUser?.Role is not (UserRole.Teacher or UserRole.Administrator)) return;
        SelectedCourse = null;
        CourseTitle = "";
        CourseDescription = "";
        CourseCategory = "Разработка";
        Section = "Новый курс";
        StatusMessage = "";
    }

    [RelayCommand] private void AskDeleteCourse() => ConfirmDelete = true;
    [RelayCommand] private void CancelDelete() => ConfirmDelete = false;
    [RelayCommand]
    private async Task DeleteCourseAsync()
    {
        if (!ConfirmDelete || SelectedCourse is null || CurrentUser is null) return;
        try
        {
            await courseService.DeleteCourseAsync(CurrentUser, SelectedCourse.Id);
            ConfirmDelete = false;
            SelectedCourse = null;
            StatusMessage = "Курс удалён.";
            await ReloadAsync();
            Section = CurrentUser.Role == UserRole.Administrator ? "Управление" : "Каталог";
        }
        catch (Exception ex) { StatusMessage = FriendlyError(ex); }
    }

    [RelayCommand]
    private async Task SaveLessonAsync()
    {
        if (!CanManageCourse || SelectedCourse is null || CurrentUser is null) return;
        var order = SelectedLesson?.OrderNumber ?? SelectedLessons.Select(l => l.OrderNumber).DefaultIfEmpty(0).Max() + 1;
        try
        {
            await courseService.SaveLessonAsync(CurrentUser, SelectedCourse.Id, SelectedLesson?.Id,
                LessonTitle, LessonDescription, LessonContent, LessonOrder > 0 ? LessonOrder : order);
            StatusMessage = "Урок сохранён.";
            LessonTitle = LessonDescription = LessonContent = "";
            LessonOrder = 0;
            SelectedLesson = null;
            await ReloadAsync();
        }
        catch (Exception ex) { StatusMessage = FriendlyError(ex); }
    }

    [RelayCommand]
    private async Task ReadLessonAsync(Lesson? lesson)
    {
        if (lesson is null || SelectedCourse is null || CurrentUser is null) return;
        try
        {
            if (!await learningService.CanReadLessonAsync(CurrentUser, SelectedCourse.Id, lesson.Id))
            {
                StatusMessage = "Запишитесь на курс, чтобы открыть урок.";
                return;
            }
            ShowLesson(lesson);
            StatusMessage = "";
        }
        catch (Exception ex) { StatusMessage = FriendlyError(ex); }
    }

    [RelayCommand]
    private void EditLesson(Lesson? lesson)
    {
        if (lesson is null || !CanManageCourse) return;
        ShowLesson(lesson);
        LessonOrder = lesson.OrderNumber;
    }

    [RelayCommand]
    private void AskDeleteLesson(Lesson? lesson)
    {
        if (!CanManageCourse || lesson is null) return;
        PendingDeleteLesson = lesson;
        ConfirmLessonDelete = true;
    }
    [RelayCommand]
    private void CancelDeleteLesson() { ConfirmLessonDelete = false; PendingDeleteLesson = null; }
    [RelayCommand]
    private async Task DeleteLessonAsync()
    {
        if (!ConfirmLessonDelete || PendingDeleteLesson is null || SelectedCourse is null || CurrentUser is null) return;
        try
        {
            await courseService.DeleteLessonAsync(CurrentUser, SelectedCourse.Id, PendingDeleteLesson.Id);
            ConfirmLessonDelete = false;
            PendingDeleteLesson = null;
            StatusMessage = "Урок удалён.";
            await ReloadAsync();
        }
        catch (Exception ex) { StatusMessage = FriendlyError(ex); }
    }

    [RelayCommand]
    private async Task SaveProfileAsync()
    {
        if (CurrentUser is null) return;
        try
        {
            CurrentUser = await profileService.UpdateAsync(CurrentUser, FullName, Email);
            StatusMessage = "Профиль обновлён.";
            NotifyShell();
        }
        catch (Exception ex) { StatusMessage = FriendlyError(ex); }
    }

    [RelayCommand]
    private async Task SaveUserAsync()
    {
        if (CurrentUser?.Role != UserRole.Administrator) return;
        try
        {
            var role = UserRoleInput switch
            {
                "Администратор" => UserRole.Administrator,
                "Преподаватель" => UserRole.Teacher,
                _ => UserRole.Student
            };
            await userService.SaveAsync(CurrentUser, SelectedUser?.Id, UserNameInput,
                UserEmailInput, UserPasswordInput, role);
            StatusMessage = "Пользователь сохранён.";
            ClearUserForm();
            await LoadUsersAsync();
        }
        catch (Exception ex) { StatusMessage = FriendlyError(ex); }
    }

    [RelayCommand]
    private void EditUser(User? user)
    {
        SelectedUser = user;
        UserNameInput = user?.FullName ?? "";
        UserEmailInput = user?.Email ?? "";
        UserRoleInput = user?.Role switch
        {
            UserRole.Administrator => "Администратор",
            UserRole.Teacher => "Преподаватель",
            _ => "Ученик"
        };
        UserPasswordInput = "";
    }

    [RelayCommand]
    private void AskDeleteUser(User? user)
    {
        if (CurrentUser?.Role != UserRole.Administrator || user is null) return;
        PendingDeleteUser = user;
        ConfirmUserDelete = true;
    }
    [RelayCommand]
    private void CancelDeleteUser() { ConfirmUserDelete = false; PendingDeleteUser = null; }
    [RelayCommand]
    private async Task DeleteUserAsync()
    {
        if (!ConfirmUserDelete || CurrentUser?.Role != UserRole.Administrator || PendingDeleteUser is null) return;
        try
        {
            await userService.DeleteAsync(CurrentUser, PendingDeleteUser.Id);
            CancelDeleteUser();
            StatusMessage = "Пользователь удалён.";
            await LoadUsersAsync();
        }
        catch (Exception ex) { StatusMessage = FriendlyError(ex); }
    }

    [RelayCommand]
    private void ClearUserForm()
    {
        SelectedUser = null;
        UserNameInput = UserEmailInput = UserPasswordInput = "";
        UserRoleInput = "Ученик";
    }

    private void ShowLesson(Lesson lesson)
    {
        SelectedLesson = lesson;
        LessonTitle = lesson.Title;
        LessonDescription = lesson.Description;
        LessonContent = lesson.Content;
    }

    private async Task ReloadAsync()
    {
        if (CurrentUser is null) return;
        try
        {
            var loaded = await courseService.GetAllAsync();
            Courses.Clear();
            foreach (var course in loaded) Courses.Add(course);
            MyCourses.Clear();
            if (CurrentUser.Role == UserRole.Student)
            {
                foreach (var course in loaded.Where(c => c.Enrollments.Any(e => e.StudentId == CurrentUser.Id))) MyCourses.Add(course);
                var progressByCourse = await learningService.GetStudentCourseProgressAsync(CurrentUser);
                foreach (var course in MyCourses)
                    course.StudentProgressPercent = progressByCourse.GetValueOrDefault(course.Id);
            }
            else if (CurrentUser.Role == UserRole.Teacher)
                foreach (var course in loaded.Where(c => c.TeacherId == CurrentUser.Id)) MyCourses.Add(course);

            Categories.Clear();
            Categories.Add("Все категории");
            foreach (var category in loaded.Select(c => c.Category).Distinct().Order()) Categories.Add(category);
            FilterCourses();

            RecentActivities.Clear();
            foreach (var activity in (await learningService.GetRecentActivitiesAsync(CurrentUser)).OrderByDescending(x => x.Date))
                RecentActivities.Add(activity.Text);
            OnPropertyChanged(nameof(HasActivities));

            var statistics = await statisticsService.GetAsync(CurrentUser);
            UserCount = statistics.Users;
            TeacherCount = statistics.Teachers;
            StudentCount = statistics.Students;
            TeacherStudentCount = statistics.TeacherStudents;
            CourseCount = CurrentUser.Role switch
            {
                UserRole.Teacher => statistics.OwnCourses,
                UserRole.Student => statistics.EnrolledCourses,
                _ => statistics.Courses
            };
            LessonCount = CurrentUser.Role switch
            {
                UserRole.Student => statistics.CompletedLessons,
                UserRole.Teacher => statistics.OwnLessons,
                _ => statistics.Lessons
            };
            StudentProgress = statistics.ProgressPercent;
            if (SelectedCourse is not null)
                SelectedCourse = Courses.FirstOrDefault(c => c.Id == SelectedCourse.Id);
            NotifyShell();
        }
        catch (Exception ex) { StatusMessage = FriendlyError(ex); }
    }

    private async Task LoadUsersAsync()
    {
        if (CurrentUser?.Role != UserRole.Administrator) return;
        try
        {
            Users.Clear();
            foreach (var user in await userService.GetAllAsync(CurrentUser)) Users.Add(user);
            FilterUsers();
            await ReloadAsync();
        }
        catch (Exception ex) { StatusMessage = FriendlyError(ex); }
    }

    private void FilterCourses()
    {
        VisibleCourses.Clear();
        var query = Courses.Where(c => (SelectedCategory == "Все категории" || c.Category == SelectedCategory) &&
            (string.IsNullOrWhiteSpace(SearchText) || c.Title.Contains(SearchText, StringComparison.CurrentCultureIgnoreCase) ||
             c.Description.Contains(SearchText, StringComparison.CurrentCultureIgnoreCase)));
        foreach (var course in query) VisibleCourses.Add(course);
        OnPropertyChanged(nameof(HasSearchResults));
        OnPropertyChanged(nameof(HasCourses));
    }

    private void FilterUsers()
    {
        VisibleUsers.Clear();
        var term = UserSearchText.Trim();
        foreach (var user in Users.Where(u => string.IsNullOrWhiteSpace(term) ||
                     u.FullName.Contains(term, StringComparison.CurrentCultureIgnoreCase) ||
                     u.Email.Contains(term, StringComparison.CurrentCultureIgnoreCase) ||
                     u.Role.ToString().Contains(term, StringComparison.CurrentCultureIgnoreCase))) VisibleUsers.Add(user);
        OnPropertyChanged(nameof(HasUsers));
    }

    private static string FriendlyError(Exception exception) => exception switch
    {
        InvalidOperationException => exception.Message,
        _ => "Не удалось выполнить операцию. Проверьте данные и повторите попытку."
    };

    private void NotifyShell()
    {
        OnPropertyChanged(nameof(IsAuthenticated));
        OnPropertyChanged(nameof(IsDashboard));
        OnPropertyChanged(nameof(IsCatalog));
        OnPropertyChanged(nameof(IsMyCourses));
        OnPropertyChanged(nameof(IsCourseDetails));
        OnPropertyChanged(nameof(IsNewCourse));
        OnPropertyChanged(nameof(IsProfile));
        OnPropertyChanged(nameof(IsAdmin));
        OnPropertyChanged(nameof(IsTeacher));
        OnPropertyChanged(nameof(IsStudent));
        OnPropertyChanged(nameof(CanManageCourse));
        OnPropertyChanged(nameof(UserDisplay));
        OnPropertyChanged(nameof(UserInitial));
        OnPropertyChanged(nameof(RoleDisplay));
        OnPropertyChanged(nameof(Greeting));
        OnPropertyChanged(nameof(ProgressText));
        OnPropertyChanged(nameof(LearningMetricTitle));
        OnPropertyChanged(nameof(LearningMetricValue));
        OnPropertyChanged(nameof(LearningMetricFootnote));
    }
}
