namespace Rerum.Application.Autenticacion;

public sealed class SesionActivaConcurrenteException(Exception causa)
    : Exception("La cuenta ya tiene una sesión activa.", causa);
