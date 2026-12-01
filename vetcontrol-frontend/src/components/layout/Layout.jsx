import { useState } from "react";
import "./Layout.css";
import Sidebar from "./Sidebar";
import Header from "./Header";

function Layout({ children, title, subtitle }) {
    const [collapsed, setCollapsed] = useState(false);
    const [mobileOpen, setMobileOpen] = useState(false);

    return (
        <div className="layout">
            <Sidebar
                collapsed={collapsed}
                setCollapsed={setCollapsed}
                mobileOpen={mobileOpen}
                onCloseMobile={() => setMobileOpen(false)}
            />

            {/* Overlay: al tocar fuera del cajón, se cierra */}
            <div
                className={`sidebar-overlay ${mobileOpen ? "visible" : ""}`}
                onClick={() => setMobileOpen(false)}
            />

            <div className={`layout-content ${collapsed ? "expanded" : ""}`}>
                <Header
                    title={title}
                    subtitle={subtitle}
                    onMenuClick={() => setMobileOpen(true)}
                />
                <main className="layout-main">{children}</main>
            </div>
        </div>
    );
}

export default Layout;