using VetControl.Application.DTOs.Appointments;
using VetControl.Application.Interfaces;
using VetControl.Domain.Entities;
using VetControl.Domain.Enums;

namespace VetControl.Application.Services;

public class AppointmentService : IAppointmentService
{
    private readonly IAppointmentRepository _appointmentRepository;
    private readonly IPetRepository _petRepository;
    private readonly IUserRepository _userRepository;
    private readonly IOwnerRepository _ownerRepository;
    private readonly IReminderService _reminderService;
    private readonly IEmailService _emailService;

    public AppointmentService(
        IAppointmentRepository appointmentRepository,
        IPetRepository petRepository,
        IUserRepository userRepository,
        IOwnerRepository ownerRepository,
        IReminderService reminderService,
        IEmailService emailService)
    {
        _appointmentRepository = appointmentRepository;
        _petRepository = petRepository;
        _userRepository = userRepository;
        _ownerRepository = ownerRepository;
        _reminderService = reminderService;
        _emailService = emailService;
    }

    public async Task<AppointmentResponseDto> CreateAsync(
        int userId,
        CreateAppointmentDto dto)
    {
        var owner = await _ownerRepository.GetByUserIdAsync(userId);

        if (owner is null)
            throw new Exception("El propietario no existe.");

        var ownerUser = await _userRepository.GetByIdAsync(userId);

        if (ownerUser is null)
            throw new Exception("El usuario propietario no existe.");

        var pet = await _petRepository.GetByIdAsync(dto.PetId);

        if (pet is null)
            throw new Exception("La mascota no existe.");

        var belongsToOwner = await _petRepository.BelongsToOwnerAsync(
            dto.PetId,
            owner.OwnerId
        );

        if (!belongsToOwner)
            throw new Exception("La mascota no pertenece al propietario.");

        var veterinarian = await _userRepository.GetByIdAsync(
            dto.VeterinarianId
        );

        if (veterinarian is null)
            throw new Exception("El veterinario no existe.");

        if (veterinarian.Role != UserRole.Veterinarian)
            throw new Exception("El usuario seleccionado no es un veterinario.");

        if (dto.DateTime <= GetArgentinaNow())
            throw new Exception("La fecha y hora del turno deben ser futuras.");

        if (!IsWithinBusinessHours(dto.DateTime))
            throw new Exception("El horario seleccionado está fuera del horario de atención.");

        var isOccupied = await _appointmentRepository.IsSlotOccupiedAsync(
            dto.VeterinarianId,
            dto.DateTime
        );

        if (isOccupied)
            throw new Exception("El horario seleccionado no está disponible.");

        var appointment = new Appointment
        {
            PetId = dto.PetId,
            VeterinarianId = dto.VeterinarianId,
            DateTime = dto.DateTime,
            Reason = dto.Reason,
            Status = AppointmentStatus.Confirmed
        };

        await _appointmentRepository.AddAsync(appointment);
        await _appointmentRepository.SaveChangesAsync();

        await _reminderService.CreateAppointmentReminderAsync(
            owner.OwnerId,
            appointment
        );

        var emailSubject = "VetControl - Turno confirmado";

        var emailBody =
            $"Hola {owner.FirstName},\n\n" +
            "Tu turno fue confirmado correctamente.\n\n" +
            $"Mascota: {pet.Name}\n" +
            $"Veterinario: {veterinarian.Name}\n" +
            $"Fecha: {appointment.DateTime:dd/MM/yyyy}\n" +
            $"Hora: {appointment.DateTime:HH:mm}\n" +
            $"Motivo: {appointment.Reason}\n\n" +
            $"Número de turno: {appointment.AppointmentId}\n\n" +
            "VetControl";

        await _emailService.SendEmailAsync(
            ownerUser.Email,
            emailSubject,
            emailBody
        );

        return MapToResponseDto(
            appointment,
            pet,
            veterinarian
        );
    }

    public async Task<List<AppointmentAvailabilityDto>> GetAvailabilityAsync(
        int veterinarianId,
        DateTime date)
    {
        var veterinarian = await _userRepository.GetByIdAsync(
            veterinarianId
        );

        if (veterinarian is null)
            throw new Exception("El veterinario no existe.");

        if (veterinarian.Role != UserRole.Veterinarian)
            throw new Exception("El usuario seleccionado no es un veterinario.");

        var appointments = await _appointmentRepository
            .GetByVeterinarianAndDateAsync(
                veterinarianId,
                date.Date
            );

        var availability = new List<AppointmentAvailabilityDto>();

        AddTimeSlots(
            availability,
            appointments,
            date.Date.AddHours(8),
            date.Date.AddHours(12)
        );

        AddTimeSlots(
            availability,
            appointments,
            date.Date.AddHours(16),
            date.Date.AddHours(20)
        );

        return availability;
    }

    public async Task<List<AppointmentResponseDto>> GetByOwnerAsync(
        int userId)
    {
        var owner = await _ownerRepository.GetByUserIdAsync(userId);

        if (owner is null)
            throw new Exception("El propietario no existe.");

        var appointments = await _appointmentRepository
            .GetByOwnerAsync(owner.OwnerId);

        return appointments
            .Select(a => MapToResponseDto(
                a,
                a.Pet,
                a.Veterinarian
            ))
            .ToList();
    }

    public async Task<List<AppointmentResponseDto>> GetAllForReceptionAsync()
    {
        var appointments = await _appointmentRepository
            .GetAllForReceptionAsync();

        return appointments
            .Select(a => MapToResponseDto(
                a,
                a.Pet,
                a.Veterinarian
            ))
            .ToList();
    }

    public async Task<AppointmentResponseDto?> GetByIdAsync(
        int appointmentId,
        int userId)
    {
        var owner = await _ownerRepository.GetByUserIdAsync(userId);

        if (owner is null)
            throw new Exception("El propietario no existe.");

        var appointment = await _appointmentRepository.GetByIdAsync(
            appointmentId
        );

        if (appointment is null)
            return null;

        if (appointment.Pet.OwnerId != owner.OwnerId)
            throw new Exception("No puede acceder a un turno que no le pertenece.");

        return MapToResponseDto(
            appointment,
            appointment.Pet,
            appointment.Veterinarian
        );
    }

    public Task UpdateAsync(
        int appointmentId,
        int userId,
        UpdateAppointmentDto dto)
    {
        throw new Exception(
            "El propietario no puede modificar un turno. Para reprogramarlo, debe comunicarse con recepción."
        );
    }

    public async Task UpdateByReceptionAsync(
        int appointmentId,
        UpdateAppointmentDto dto)
    {
        var appointment = await _appointmentRepository.GetByIdAsync(appointmentId);

        if (appointment is null)
            throw new Exception("El turno no existe.");

        if (appointment.Status == AppointmentStatus.Completed)
            throw new Exception("No se puede modificar un turno ya atendido.");

        if (appointment.Status == AppointmentStatus.Cancelled)
            throw new Exception("No se puede modificar un turno cancelado.");

        if (appointment.DateTime <= GetArgentinaNow())
            throw new Exception("No se puede reprogramar un turno cuya fecha y hora ya pasaron.");

        var veterinarian = await _userRepository.GetByIdAsync(dto.VeterinarianId);

        if (veterinarian is null)
            throw new Exception("El veterinario no existe.");

        if (veterinarian.Role != UserRole.Veterinarian)
            throw new Exception("El usuario seleccionado no es un veterinario.");

        if (dto.DateTime <= GetArgentinaNow())
            throw new Exception("La nueva fecha y hora del turno deben ser futuras.");

        if (!IsWithinBusinessHours(dto.DateTime))
            throw new Exception("El horario seleccionado está fuera del horario de atención.");

        var isOccupied = await _appointmentRepository.IsSlotOccupiedAsync(
            dto.VeterinarianId,
            dto.DateTime,
            appointmentId
        );

        if (isOccupied)
            throw new Exception("El horario seleccionado no está disponible.");

        appointment.VeterinarianId = dto.VeterinarianId;
        appointment.DateTime = dto.DateTime;

        await _appointmentRepository.UpdateAsync(appointment);
        await _appointmentRepository.SaveChangesAsync();

        await _reminderService.CreateAppointmentReminderAsync(
            appointment.Pet.OwnerId,
            appointment
        );

        var ownerEmail = appointment.Pet.Owner.User.Email;
        var ownerName = appointment.Pet.Owner.FirstName;

        var emailSubject = "VetControl - Turno modificado";

        var emailBody =
            $"Hola {ownerName},\n\n" +
            $"Te informamos que el turno de {appointment.Pet.Name} fue modificado por recepción.\n\n" +
            $"Nueva fecha: {appointment.DateTime:dd/MM/yyyy}\n" +
            $"Nuevo horario: {appointment.DateTime:HH:mm}\n" +
            $"Veterinario: {veterinarian.Name}\n" +
            $"Motivo: {appointment.Reason}\n\n" +
            "Si no podés asistir en el nuevo horario, podés cancelar el turno desde VetControl y solicitar uno nuevo en otro horario disponible.\n\n" +
            "VetControl";

        await _emailService.SendEmailAsync(
            ownerEmail,
            emailSubject,
            emailBody
        );
    }

    public async Task CancelByReceptionAsync(int appointmentId)
    {
        var appointment = await _appointmentRepository.GetByIdAsync(appointmentId);

        if (appointment is null)
            throw new Exception("El turno no existe.");
        if (appointment.Status == AppointmentStatus.Cancelled)
            throw new Exception("El turno ya está cancelado.");
        if (appointment.Status == AppointmentStatus.Completed)
            throw new Exception("No se puede cancelar un turno ya atendido.");
        if (appointment.DateTime <= GetArgentinaNow())
            throw new Exception("No se puede cancelar un turno cuya fecha y hora ya pasaron.");
        var ownerEmail = appointment.Pet.Owner.User.Email;
        var ownerName = appointment.Pet.Owner.FirstName;
        var petName = appointment.Pet.Name;
        var veterinarianName = appointment.Veterinarian.Name;
        var appointmentDate = appointment.DateTime;
        appointment.Status = AppointmentStatus.Cancelled;

        await _appointmentRepository.UpdateAsync(appointment);
        await _appointmentRepository.SaveChangesAsync();
        var emailSubject = "VetControl - Turno cancelado";
        var emailBody =
            $"Hola {ownerName},\n\n" +
            $"Te informamos que el turno de {petName} fue cancelado por recepción.\n\n" +
            $"Fecha: {appointmentDate:dd/MM/yyyy}\n" +
            $"Hora: {appointmentDate:HH:mm}\n" +
            $"Veterinario: {veterinarianName}\n\n" +
            "Si necesitás una nueva atención, podés solicitar otro turno desde VetControl en un horario disponible.\n\n" +
            "VetControl";
        await _emailService.SendEmailAsync(
            ownerEmail,
            emailSubject,
            emailBody
        );
    }

    public async Task CancelAsync(
        int appointmentId,
        int userId)
    {
        var owner = await _ownerRepository.GetByUserIdAsync(userId);

        if (owner is null)
            throw new Exception("El propietario no existe.");

        var appointment = await _appointmentRepository.GetByIdAsync(
            appointmentId
        );

        if (appointment is null)
            throw new Exception("El turno no existe.");

        if (appointment.Pet.OwnerId != owner.OwnerId)
            throw new Exception("No puede cancelar un turno que no le pertenece.");

        if (appointment.Status == AppointmentStatus.Cancelled)
            throw new Exception("El turno ya está cancelado.");

        if (appointment.Status == AppointmentStatus.Completed)
            throw new Exception("No se puede cancelar un turno ya atendido.");

        appointment.Status = AppointmentStatus.Cancelled;

        await _appointmentRepository.UpdateAsync(appointment);
        await _appointmentRepository.SaveChangesAsync();
    }

    public async Task<List<AppointmentResponseDto>> GetCompletedByVeterinarianAsync(
        int veterinarianId)
    {
        var appointments = await _appointmentRepository
            .GetCompletedByVeterinarianAsync(veterinarianId);

        return appointments
            .Select(a => MapToResponseDto(
                a,
                a.Pet,
                a.Veterinarian
            ))
            .ToList();
    }

    private static DateTime GetArgentinaNow()
    {
        var timeZoneId = OperatingSystem.IsWindows()
            ? "Argentina Standard Time"
            : "America/Argentina/Cordoba";

        var argentinaTimeZone = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);

        return TimeZoneInfo.ConvertTimeFromUtc(
            DateTime.UtcNow,
            argentinaTimeZone
        );
    }

    private static bool IsWithinBusinessHours(
        DateTime dateTime)
    {
        var time = dateTime.TimeOfDay;

        var morningStart = new TimeSpan(8, 0, 0);
        var morningEnd = new TimeSpan(12, 0, 0);

        var afternoonStart = new TimeSpan(16, 0, 0);
        var afternoonEnd = new TimeSpan(20, 0, 0);

        return
            (time >= morningStart && time < morningEnd) ||
            (time >= afternoonStart && time < afternoonEnd);
    }

    private static void AddTimeSlots(
        List<AppointmentAvailabilityDto> availability,
        List<Appointment> appointments,
        DateTime start,
        DateTime end)
    {
        var current = start;

        while (current < end)
        {
            var isOccupied = appointments.Any(a =>
                a.DateTime == current &&
                a.Status != AppointmentStatus.Cancelled
            );

            var isPast = current <= GetArgentinaNow();

            availability.Add(new AppointmentAvailabilityDto
            {
                DateTime = current,
                Available = !isOccupied && !isPast
            });

            current = current.AddMinutes(30);
        }
    }

    public async Task<List<AppointmentResponseDto>> GetPendingByVeterinarianAsync(
        int veterinarianId)
    {
        var veterinarian = await _userRepository.GetByIdAsync(
            veterinarianId
        );

        if (veterinarian is null)
            throw new Exception("El veterinario no existe.");

        var appointments = await _appointmentRepository
            .GetPendingByVeterinarianAsync(veterinarianId);

        return appointments
            .Select(a => MapToResponseDto(
                a,
                a.Pet,
                a.Veterinarian
            ))
            .ToList();
    }

    private static AppointmentResponseDto MapToResponseDto(
        Appointment appointment,
        Pet pet,
        User veterinarian)
    {
        return new AppointmentResponseDto
        {
            AppointmentId = appointment.AppointmentId,
            PetId = appointment.PetId,
            PetName = pet.Name,
            OwnerId = pet.OwnerId,
            OwnerName = GetOwnerName(pet.Owner),
            OwnerEmail = pet.Owner?.User?.Email ?? string.Empty,
            VeterinarianId = appointment.VeterinarianId,
            VeterinarianName = veterinarian.Name,
            DateTime = appointment.DateTime,
            Reason = appointment.Reason,
            Status = appointment.Status.ToString()
        };
    }

    private static string GetOwnerName(Owner? owner)
    {
        if (owner is null)
            return string.Empty;

        if (!string.IsNullOrWhiteSpace(owner.User?.Name))
            return owner.User.Name;

        return $"{owner.FirstName} {owner.LastName}".Trim();
    }
}