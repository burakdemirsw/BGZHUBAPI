using System;
using System.Collections.Generic;

namespace Application.DTOs.NotificationUser;

public record SendNotificationRequest(
    Guid NotificationId,
    List<Guid> UserIds);
