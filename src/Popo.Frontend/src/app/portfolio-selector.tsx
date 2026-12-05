"use client";

import { App, Button, Dropdown, Input, Modal } from "antd";
import type { MenuProps } from "antd";
import { CheckOutlined, DownOutlined, PlusOutlined, WalletOutlined } from "@ant-design/icons";
import { useEffect, useState } from "react";
import { portfolioLedgerApi, type Portfolio } from "../lib/portfolio-ledger-api";
import { buildPortfolioMenu, portfolioSelectionKey, resolvePortfolioSelection } from "../lib/portfolio-selection";

export function PortfolioSelector() {
  const { message } = App.useApp();
  const [portfolios, setPortfolios] = useState<Portfolio[]>([]);
  const [selected, setSelected] = useState<number>();
  const [open, setOpen] = useState(false);
  const [name, setName] = useState("");
  const [saving, setSaving] = useState(false);

  useEffect(() => {
    let active = true;
    portfolioLedgerApi.getPortfolios().then(items => {
      if (!active) return;
      const stored = window.sessionStorage.getItem(portfolioSelectionKey);
      const id = resolvePortfolioSelection(stored, items);
      setPortfolios(items);
      setSelected(id);
      if (stored !== null && stored !== String(id)) {
        window.sessionStorage.setItem(portfolioSelectionKey, String(id));
        window.location.reload();
      }
    }).catch(error => { if (active) message.error(error instanceof Error ? error.message : "Не удалось загрузить портфели."); });
    return () => { active = false; };
  }, [message]);

  function choose(id: number) {
    if (id === selected) return;
    window.sessionStorage.setItem(portfolioSelectionKey, String(id));
    window.location.reload();
  }

  async function create() {
    const trimmed = name.trim();
    if (!trimmed) return;
    setSaving(true);
    try {
      const portfolio = await portfolioLedgerApi.createPortfolio(trimmed);
      window.sessionStorage.setItem(portfolioSelectionKey, String(portfolio.id));
      window.location.reload();
    } catch (error) {
      message.error(error instanceof Error ? error.message : "Не удалось создать портфель.");
      setSaving(false);
    }
  }

  const portfolioItems = buildPortfolioMenu(portfolios, selected);
  const menuItems: MenuProps["items"] = [
    ...portfolioItems.filter(item => item.key !== "create").map(item => ({
      key: item.key,
      label: <span className="portfolio-menu-label"><span>{item.label}</span>{item.selected && <CheckOutlined aria-label="Выбран" />}</span>
    })),
    { type: "divider" },
    { key: "create", icon: <PlusOutlined />, label: "Создать портфель", className: "portfolio-menu-create" }
  ];
  const handleMenuClick: MenuProps["onClick"] = ({ key }) => {
    if (key === "create") {
      setName("");
      setOpen(true);
      return;
    }
    const portfolio = portfolios.find(item => `portfolio:${item.id}` === key);
    if (portfolio) choose(portfolio.id);
  };

  return (
    <>
      <div className="portfolio-selector">
        <Dropdown trigger={["click"]} placement="bottomRight" menu={{ items: menuItems, onClick: handleMenuClick, selectable: true, selectedKeys: selected === undefined ? [] : [`portfolio:${selected}`] }}>
          <Button className="portfolio-selector-trigger" aria-label="Выбрать портфель" aria-haspopup="menu">
            <WalletOutlined aria-hidden="true" />
            <span className="portfolio-selector-name">{portfolios.find(item => item.id === selected)?.name ?? "Портфель"}</span>
            <DownOutlined aria-hidden="true" />
          </Button>
        </Dropdown>
      </div>
      <Modal title="Новый портфель" open={open} onCancel={() => setOpen(false)} onOk={create} confirmLoading={saving} okText="Создать" cancelText="Отмена" okButtonProps={{ disabled: !name.trim() }}>
        <Input aria-label="Название портфеля" value={name} onChange={event => setName(event.target.value)} onPressEnter={create} maxLength={200} placeholder="Название" />
      </Modal>
    </>
  );
}
