import "./Header.css";

import { useEffect, useState } from "react";
import { useLocation } from "react-router-dom";
import { Menu } from "lucide-react";
import ReminderBell from "../../modules/reminder/components/ReminderBell";
import { useAuth } from "../../context/AuthContext";
import { isOwner } from "../../utils/authUtils";

function Header({
    title,
    subtitle,
    onMenuClick
}) {

    const location = useLocation();

    const { user } = useAuth();
    const owner = isOwner();

    const [currentDate, setCurrentDate] = useState(new Date());

    useEffect(() => {

        const interval = setInterval(() => {

            setCurrentDate(new Date());

        }, 60000);

        return () => clearInterval(interval);

    }, []);

    const pageInfo = {

        "/dashboard": {
            title: "Inicio",
            subtitle: user?.firstName
                ? `¡Hola, ${user.firstName}! 👋`
                : "¡Hola! 👋"
        },

        "/appointments": {
            title: "Turnos",
            subtitle: "Gestioná tus próximos turnos."
        },

        "/pets": {
            title: "Mis Mascotas",
            subtitle: "Administrá la información de tus mascotas."
        },

        "/vaccines": {
            title: "Vacunas",
            subtitle: user?.role === "Admin"
                ? "Administrá el catálogo y stock disponible."
                : "Consultá las vacunas aplicadas a tus mascotas."
        },

        "/medical-records": {
            title: "Historial Médico",
            subtitle: "Revisá el historial clínico de tus mascotas."
        },

        "/profile": {
            title: "Mi Perfil",
            subtitle: "Administrá tu información personal."
        },

        "/users": {
            title: "Usuarios y roles",
            subtitle: "Administración de cuentas del sistema."
        },

        "/reminders": {
            title: "Recordatorios",
            subtitle: "Consultá tus notificaciones y avisos."
        }

    };

    const routePage =
        pageInfo[location.pathname] || {
            title: "VetControl",
            subtitle: "Tu veterinaria digital."
        };

    const currentPage = {
        title: title || routePage.title,
        subtitle: subtitle || routePage.subtitle
    };

    const date = currentDate.toLocaleDateString("es-AR", {
        weekday: "long",
        day: "numeric",
        month: "long",
        year: "numeric"
    });

    const time = currentDate.toLocaleTimeString("es-AR", {
        hour: "2-digit",
        minute: "2-digit"
    });

    const initials = user
        ? `${user.firstName?.charAt(0) ?? ""}${user.lastName?.charAt(0) ?? ""}`
            .toUpperCase()
        : "";

    const roleLabel =
        user?.role === "Veterinarian"
            ? "Veterinario"
            : user?.role === "Admin"
                ? "Administrador"
                : user?.role === "Reception"
                    ? "Recepción"
                    : null;

    return (

        <header className="header">

            <div className="header-left">

                <button type="button" className="header-menu-btn"
                    onClick={onMenuClick} aria-label="Abrir menú">
                    <Menu size={22} />
                </button>

                <div className="header-title">

                    <h1>{currentPage.title}</h1>

                    <p>{currentPage.subtitle}</p>

                    <span>
                        {date} • {time} hs
                    </span>

                </div>

            </div>

            <div className="header-actions">

                {owner && (

                    <ReminderBell />

                )}

                {owner && (

                    <div className="header-divider"></div>

                )}

                <button
                    type="button"
                    className="header-user"
                >

                    <div className="avatar">

                        {user?.photo ? (

                            <img
                                src={user.photo}
                                alt={`Foto de ${user.firstName}`}
                            />

                        ) : (

                            initials || "VC"

                        )}

                    </div>

                    <div className="header-user-info">

                        <strong>

                            {user
                                ? `${user.firstName} ${user.lastName ?? ""}`
                                : "Usuario"
                            }

                        </strong>

                        {roleLabel && (

                            <small>{roleLabel}</small>

                        )}

                    </div>

                </button>

            </div>

        </header>

    );

}

export default Header;