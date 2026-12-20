"use client";

import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import { App as AntdApp, Alert, Button, Card, Col, Empty, Form, Input, InputNumber, Modal, Row, Select, Space, Spin, Switch, Table, Tag, Typography } from "antd";
import type { ColumnsType } from "antd/es/table";
import { recommendationMonitorsApi, type RecommendationMonitor, type RecommendationMonitorExclusions, type RecommendationMonitorIssuer, type RecommendationMonitorRun, type RecommendationMonitorRunDetails } from "../../lib/recommendation-monitors-api";
import { formatMonitorRunStatus, getLatestMonitorRun, normalizeExcludedSecurityIds, toMonitorFormValues, toMonitorRequest, type RecommendationMonitorFormValues } from "../../lib/recommendation-monitors-page-model";
import type { CashRecommendationBond, CreditRating } from "../../lib/cash-investment-recommendations-api";

const ratingValues: CreditRating[] = [
  "AAA", "AAA_minus", "AA_plus", "AA", "AA_minus", "A_plus", "A", "A_minus", "BBB_plus", "BBB", "BBB_minus",
  "BB_plus", "BB", "BB_minus", "B_plus", "B", "B_minus", "CCC", "CC", "C", "D"
];
const ratingOptions = ratingValues.map(value => ({ value, label: value.replace("_minus", "−").replace("_plus", "+") }));
const numberFormat = new Intl.NumberFormat("ru-RU", { maximumFractionDigits: 2 });
const dateTimeFormat = new Intl.DateTimeFormat("ru-RU", { dateStyle: "short", timeStyle: "medium", timeZone: "Europe/Moscow" });
const dateFormat = new Intl.DateTimeFormat("ru-RU", { dateStyle: "short", timeZone: "Europe/Moscow" });

function formatMoscowDate(value: string | null) {
  return value ? dateFormat.format(new Date(`${value.slice(0, 10)}T00:00:00+03:00`)) : "—";
}

function formatSettings(monitor: RecommendationMonitor) {
  const maximumRating = monitor.settings.maximumRating
    ? `–${monitor.settings.maximumRating.replace("_minus", "−").replace("_plus", "+")}`
    : " и выше";
  return `${monitor.settings.minimumRating.replace("_minus", "−").replace("_plus", "+")}${maximumRating}, YTM ${numberFormat.format(monitor.settings.minimumYtm)}–${numberFormat.format(monitor.settings.maximumYtm)}%`;
}

function getSnapshotColumns(): ColumnsType<CashRecommendationBond> {
  return [
    {
      title: "Бумага",
      dataIndex: "secId",
      width: 155,
      render: (secId: string, row) => <Space orientation="vertical" size={0}><Typography.Text strong>{secId}</Typography.Text><Typography.Text type="secondary">{row.boardId}</Typography.Text></Space>
    },
    { title: "Эмитент", dataIndex: "issuerName", width: 210 },
    { title: "YTM (расчёт)", dataIndex: "ytm", align: "right", width: 120, render: (value: number) => `${numberFormat.format(value)}%` },
    { title: "Рейтинг", dataIndex: "rating", width: 115, render: (value: string) => value.replace("_minus", "−").replace("_plus", "+") },
    { title: "Цена", dataIndex: "buyPrice", align: "right", width: 140, render: (value: number, row) => `${numberFormat.format(value)} ${row.currencyId}` },
    { title: "Дата YTM", dataIndex: "yieldDate", width: 125, render: formatMoscowDate },
    { title: "Погашение", dataIndex: "maturityDate", width: 125, render: formatMoscowDate },
    { title: "Купон", dataIndex: "couponType", width: 125, render: (value: string) => value === "Floating" ? "Флоатер" : "Фиксированный" },
    { title: "Ликвидность, шт.", dataIndex: "medianDailyVolume", align: "right", width: 155, render: (value: number) => numberFormat.format(value) }
  ];
}

function getRunColumns(onSelect: (run: RecommendationMonitorRun) => void): ColumnsType<RecommendationMonitorRun> {
  return [
    { title: "Последняя проверка МСК", key: "lastCheck", width: 240, render: (_, run) => <Space size={6}>{dateTimeFormat.format(new Date(run.completedAt ?? run.startedAt))}{run.isManual && <Tag color="purple">Ручной</Tag>}</Space> },
    { title: "Статус", dataIndex: "status", width: 130, render: (value: RecommendationMonitorRun["status"]) => <Tag color={value === "Failed" ? "red" : value === "Completed" ? "green" : "blue"}>{formatMonitorRunStatus(value)}</Tag> },
    { title: "Бумаги", dataIndex: "candidateCount", align: "right", width: 100 },
    { title: "", key: "action", width: 155, render: (_, run) => <Button type="link" onClick={() => onSelect(run)}>Открыть список</Button> }
  ];
}

export default function RecommendationMonitorsPage() {
  const [form] = Form.useForm<RecommendationMonitorFormValues>();
  const { message, modal } = AntdApp.useApp();
  const [monitors, setMonitors] = useState<RecommendationMonitor[]>([]);
  const [issuers, setIssuers] = useState<RecommendationMonitorIssuer[]>([]);
  const [tradingCurrencies, setTradingCurrencies] = useState<string[]>([]);
  const [faceUnits, setFaceUnits] = useState<string[]>([]);
  const [exclusions, setExclusions] = useState<RecommendationMonitorExclusions>({ issuerIds: [], securityIds: [] });
  const [draftExclusions, setDraftExclusions] = useState<RecommendationMonitorExclusions>({ issuerIds: [], securityIds: [] });
  const [exclusionsOpen, setExclusionsOpen] = useState(false);
  const [selectedMonitorId, setSelectedMonitorId] = useState<number | null>(null);
  const [runs, setRuns] = useState<RecommendationMonitorRun[]>([]);
  const [selectedRunId, setSelectedRunId] = useState<number | null>(null);
  const [runDetails, setRunDetails] = useState<RecommendationMonitorRunDetails | null>(null);
  const followLatestRun = useRef(true);
  const historyRequestId = useRef(0);
  const [loading, setLoading] = useState(true);
  const [runsLoading, setRunsLoading] = useState(false);
  const [savingExclusions, setSavingExclusions] = useState(false);
  const [editingId, setEditingId] = useState<number | null>(null);
  const [editorOpen, setEditorOpen] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const selectedMonitor = monitors.find(monitor => monitor.id === selectedMonitorId) ?? null;
  const runColumns = useMemo(() => getRunColumns(run => void selectRun(run.id)), []);

  const loadMonitors = useCallback(async (preferredId?: number | null) => {
    const result = await recommendationMonitorsApi.getMonitors();
    setMonitors(result);
    setSelectedMonitorId(currentId => {
      if (preferredId !== undefined) {
        if (preferredId !== null && result.some(monitor => monitor.id === preferredId)) return preferredId;
        return result[0]?.id ?? null;
      }
      return result.some(monitor => monitor.id === currentId)
        ? currentId
        : result[0]?.id ?? null;
    });
  }, []);

  const loadRuns = useCallback(async (monitorId: number, preferredRunId?: number | null) => {
    const requestId = ++historyRequestId.current;
    setRunsLoading(true);
    try {
      const result = await recommendationMonitorsApi.getRuns(monitorId);
      if (requestId !== historyRequestId.current) return;
      setRuns(result);
      const latest = getLatestMonitorRun(result);
      const selectedRun = preferredRunId == null || followLatestRun.current
        ? latest
        : result.find(run => run.id === preferredRunId) ?? latest;
      setSelectedRunId(selectedRun?.id ?? null);
      if (selectedRun) {
        const details = await recommendationMonitorsApi.getRunDetails(selectedRun.id);
        if (requestId !== historyRequestId.current) return;
        setRunDetails(details);
      } else {
        setRunDetails(null);
      }
    } catch (reason) {
      if (requestId === historyRequestId.current) setError(reason instanceof Error ? reason.message : "Не удалось загрузить историю.");
    } finally {
      if (requestId === historyRequestId.current) setRunsLoading(false);
    }
  }, []);

  const loadPage = useCallback(async () => {
    setLoading(true);
    setError(null);
    try {
      const [exclusionResult, referenceData] = await Promise.all([
        recommendationMonitorsApi.getExclusions(),
        recommendationMonitorsApi.getReferenceData()
      ]);
      setExclusions({
        issuerIds: exclusionResult.issuerIds,
        securityIds: normalizeExcludedSecurityIds(exclusionResult.securityIds)
      });
      setIssuers(referenceData.issuers);
      setTradingCurrencies(referenceData.tradingCurrencies);
      setFaceUnits(referenceData.faceUnits);
      await loadMonitors();
    } catch (reason) {
      setError(reason instanceof Error ? reason.message : "Не удалось загрузить мониторы.");
    } finally {
      setLoading(false);
    }
  }, [loadMonitors]);

  useEffect(() => { void loadPage(); }, [loadPage]);

  useEffect(() => {
    historyRequestId.current++;
    setRuns([]);
    setRunDetails(null);
    setSelectedRunId(null);
    if (selectedMonitorId == null) {
      setRunsLoading(false);
      return;
    }
    followLatestRun.current = true;
    void loadRuns(selectedMonitorId);
    return () => { historyRequestId.current++; };
  }, [selectedMonitorId, loadRuns]);

  useEffect(() => {
    if (selectedMonitorId == null || !selectedMonitor?.isActive) return;
    const timer = window.setInterval(() => {
      void loadMonitors();
      void loadRuns(selectedMonitorId, selectedRunId);
    }, 60_000);
    return () => window.clearInterval(timer);
  }, [selectedMonitorId, selectedRunId, selectedMonitor?.isActive, loadMonitors, loadRuns]);

  async function selectRun(runId: number) {
    const requestId = ++historyRequestId.current;
    followLatestRun.current = false;
    setSelectedRunId(runId);
    setRunsLoading(true);
    try {
      const details = await recommendationMonitorsApi.getRunDetails(runId);
      if (requestId === historyRequestId.current) setRunDetails(details);
    } catch (reason) {
      if (requestId === historyRequestId.current) setError(reason instanceof Error ? reason.message : "Не удалось загрузить снимок.");
    } finally {
      if (requestId === historyRequestId.current) setRunsLoading(false);
    }
  }

  function openExclusions() {
    setDraftExclusions({ issuerIds: [...exclusions.issuerIds], securityIds: [...exclusions.securityIds] });
    setExclusionsOpen(true);
  }

  async function saveExclusions() {
    setSavingExclusions(true);
    try {
      const normalized = {
        issuerIds: [...new Set(draftExclusions.issuerIds)].sort((left, right) => left - right),
        securityIds: normalizeExcludedSecurityIds(draftExclusions.securityIds)
      };
      await recommendationMonitorsApi.updateExclusions(normalized);
      setExclusions(normalized);
      setExclusionsOpen(false);
      message.success("Общие исключения сохранены.");
    } catch (reason) {
      message.error(reason instanceof Error ? reason.message : "Не удалось сохранить исключения.");
    } finally {
      setSavingExclusions(false);
    }
  }

  function openCreate() {
    setEditingId(null);
    form.setFieldsValue({
      name: "",
      minimumRating: "AA_minus",
      maximumRating: null,
      minimumMaturityDays: 30,
      maximumMaturityDays: 730,
      minimumMedianDailyVolume: 1_000,
      offerWindowDays: 90,
      minimumYtm: 15,
      maximumYtm: 30,
      instrumentType: "Any",
      faceUnit: null,
      currencyId: null
    });
    setEditorOpen(true);
  }

  function openEdit(monitor: RecommendationMonitor) {
    setEditingId(monitor.id);
    form.setFieldsValue(toMonitorFormValues(monitor));
    setEditorOpen(true);
  }

  async function saveMonitor() {
    try {
      const values = await form.validateFields();
      const request = toMonitorRequest(values);
      const saved = editingId == null
        ? await recommendationMonitorsApi.createMonitor(request)
        : await recommendationMonitorsApi.updateMonitor(editingId, request);
      setEditorOpen(false);
      message.success(editingId == null ? "Монитор создан." : "Настройки монитора сохранены.");
      await loadMonitors(saved.id);
    } catch (reason) {
      if (reason && typeof reason === "object" && "errorFields" in reason) return;
      message.error(reason instanceof Error ? reason.message : "Не удалось сохранить монитор.");
    }
  }

  async function toggleMonitor(monitor: RecommendationMonitor, isActive: boolean) {
    try {
      await recommendationMonitorsApi.setMonitorActive(monitor.id, isActive);
      await loadMonitors(monitor.id);
      message.success(isActive ? "Монитор запущен." : "Монитор приостановлен.");
    } catch (reason) {
      message.error(reason instanceof Error ? reason.message : "Не удалось изменить состояние монитора.");
    }
  }

  function deleteMonitor(monitor: RecommendationMonitor) {
    modal.confirm({
      title: `Удалить монитор «${monitor.name}»?`,
      content: "Монитор и вся его история запусков будут удалены без возможности восстановления.",
      okText: "Удалить",
      cancelText: "Отмена",
      okButtonProps: { danger: true },
      onOk: async () => {
        await recommendationMonitorsApi.deleteMonitor(monitor.id);
        await loadMonitors(null);
        message.success("Монитор и его история удалены.");
      }
    });
  }

  const issuerOptions = issuers.map(issuer => ({ value: issuer.id, label: `${issuer.name} · ${issuer.id}` }));
  const issuerNames = new Map(issuers.map(issuer => [issuer.id, issuer.name]));

  if (loading) return <main className="app-content"><Spin size="large" /></main>;

  return (
    <main className="app-content recommendations-page">
      <Space orientation="vertical" size="large" style={{ width: "100%" }}>
        <div style={{ display: "flex", justifyContent: "space-between", alignItems: "flex-start", gap: 16, flexWrap: "wrap" }}>
          <div>
            <Typography.Title level={2}>Мониторы рекомендаций</Typography.Title>
            <Typography.Paragraph type="secondary">
              Каждый монитор отдельно проверяет облигации калькулятором YTM каждые 5 минут с 09:00 до 22:00 по Москве.
              История сохраняет изменения состава бумаг и обновляет показатели при повторной проверке.
            </Typography.Paragraph>
          </div>
          <Button onClick={openExclusions}>
            Общие исключения ({exclusions.issuerIds.length + exclusions.securityIds.length})
          </Button>
        </div>

        {error && <Alert type="error" showIcon message={error} />}

        <Modal
          title="Общие исключения"
          open={exclusionsOpen}
          onCancel={() => { if (!savingExclusions) setExclusionsOpen(false); }}
          onOk={() => void saveExclusions()}
          confirmLoading={savingExclusions}
          okText="Сохранить"
          cancelText="Отмена"
          width={760}
          styles={{ body: { maxHeight: "65vh", overflowY: "auto" } }}
        >
          <Typography.Paragraph type="secondary">
            Эти исключения применяются ко всем мониторам и ручному расчёту рекомендаций.
          </Typography.Paragraph>
          <div style={{ display: "flex", flexDirection: "column", gap: 16 }}>
            <div>
              <Typography.Text strong>Эмитенты</Typography.Text>
              <Select
                aria-label="Добавить исключённого эмитента"
                showSearch
                optionFilterProp="label"
                placeholder="Найти и добавить эмитента"
                options={issuerOptions.filter(option => !draftExclusions.issuerIds.includes(option.value))}
                value={null}
                onChange={(issuerId: number) => setDraftExclusions(current => ({
                  ...current,
                  issuerIds: [...new Set([...current.issuerIds, issuerId])]
                }))}
                style={{ width: "100%", marginTop: 8 }}
              />
              <div style={{ display: "flex", flexDirection: "column", gap: 8, marginTop: 12 }}>
                <Typography.Text type="secondary">Исключено эмитентов: {draftExclusions.issuerIds.length}</Typography.Text>
                {draftExclusions.issuerIds.map(issuerId => {
                  const name = issuerNames.get(issuerId) ?? `Эмитент ${issuerId}`;
                  return (
                    <div key={issuerId} style={{ display: "flex", alignItems: "flex-start", justifyContent: "space-between", gap: 12 }}>
                      <div style={{ minWidth: 0, overflowWrap: "anywhere" }}>
                        <Typography.Text>{name}</Typography.Text> <Typography.Text type="secondary">· {issuerId}</Typography.Text>
                      </div>
                      <Button type="text" danger size="small" aria-label={`Убрать из исключений: ${name}`} onClick={() => setDraftExclusions(current => ({
                        ...current,
                        issuerIds: current.issuerIds.filter(id => id !== issuerId)
                      }))}>Убрать</Button>
                    </div>
                  );
                })}
              </div>
            </div>
            <div>
              <Typography.Text strong>Бумаги</Typography.Text>
              <Select
                mode="tags"
                tokenSeparators={[",", ";", " "]}
                placeholder="Введите SECID и нажмите Enter"
                value={draftExclusions.securityIds}
                onChange={securityIds => setDraftExclusions(current => ({ ...current, securityIds: normalizeExcludedSecurityIds(securityIds) }))}
                style={{ width: "100%", marginTop: 8 }}
              />
            </div>
          </div>
        </Modal>

        <Card
          title="Мониторы"
          extra={<Button type="primary" onClick={openCreate}>Создать монитор</Button>}
        >
          {monitors.length === 0 ? <Empty description="Мониторов пока нет" /> : (
            <Space orientation="vertical" size="middle" style={{ width: "100%" }}>
              {monitors.map(monitor => (
                <Card
                  key={monitor.id}
                  size="small"
                  style={{ borderColor: selectedMonitorId === monitor.id ? "#1677ff" : undefined }}
                  onClick={() => { if (monitor.id !== selectedMonitorId) historyRequestId.current++; setSelectedMonitorId(monitor.id); }}
                >
                  <Row gutter={[12, 12]} align="middle" justify="space-between">
                    <Col xs={24} md={12}>
                      <Space orientation="vertical" size={3}>
                        <Space wrap>
                          <Typography.Text strong>{monitor.name}</Typography.Text>
                          <Tag color={monitor.isActive ? "green" : "default"}>{monitor.isActive ? "Работает" : "Приостановлен"}</Tag>
                        </Space>
                        <Typography.Text type="secondary">{formatSettings(monitor)}</Typography.Text>
                      </Space>
                    </Col>
                    <Col xs={24} md={12}>
                      <Space wrap onClick={event => event.stopPropagation()}>
                        <Switch checked={monitor.isActive} checkedChildren="Вкл" unCheckedChildren="Пауза" onChange={checked => void toggleMonitor(monitor, checked)} />
                        <Button onClick={() => openEdit(monitor)}>Настроить</Button>
                        <Button danger onClick={() => deleteMonitor(monitor)}>Удалить</Button>
                      </Space>
                    </Col>
                  </Row>
                </Card>
              ))}
            </Space>
          )}
        </Card>

        {selectedMonitor && (
          <Card title={`История: ${selectedMonitor.name}`} extra={<Button onClick={() => void loadRuns(selectedMonitor.id, selectedRunId)} loading={runsLoading}>Обновить</Button>}>
            <Typography.Paragraph type="secondary">
              При неизменном составе обновляются время проверки и показатели последнего снимка. Новый снимок появляется при изменении состава.
            </Typography.Paragraph>
            {runs.length === 0 ? <Empty description="Запусков пока нет. Первый запуск будет в ближайший слот расписания." /> : (
              <Table
                rowKey="id"
                size="small"
                columns={runColumns}
                dataSource={runs}
                loading={runsLoading}
                pagination={{ pageSize: 10, showSizeChanger: true, pageSizeOptions: [10, 25, 50] }}
                scroll={{ x: 700 }}
              />
            )}
            {runDetails && selectedRunId != null && (
              <div style={{ marginTop: 24 }}>
                <Typography.Title level={4}>
                  Снимок от {dateTimeFormat.format(new Date(runDetails.run.completedAt ?? runDetails.run.startedAt))}
                  {runDetails.run.status === "Failed" ? " · ошибка расчёта" : ` · ${runDetails.candidates.length} бумаг`}
                </Typography.Title>
                {runDetails.run.error && <Alert type="error" showIcon message={runDetails.run.error} style={{ marginBottom: 16 }} />}
                {runDetails.run.status === "Running" ? <Spin /> : runDetails.candidates.length === 0 ? <Empty description="В этом запуске бумаги не подошли под критерии." /> : (
                  <Table
                    rowKey={row => `${row.secId}:${row.boardId}`}
                    size="small"
                    columns={getSnapshotColumns()}
                    dataSource={runDetails.candidates}
                    pagination={{ pageSize: 20, showSizeChanger: true, pageSizeOptions: [20, 50, 100] }}
                    scroll={{ x: 1_200 }}
                  />
                )}
              </div>
            )}
          </Card>
        )}

        <Modal
          title={editingId == null ? "Новый монитор" : "Настройки монитора"}
          open={editorOpen}
          onCancel={() => setEditorOpen(false)}
          onOk={() => void saveMonitor()}
          okText="Сохранить"
          cancelText="Отмена"
          width={760}
          destroyOnHidden
        >
          <Form form={form} layout="vertical">
            <Form.Item name="name" label="Название" rules={[{ required: true, whitespace: true, message: "Укажите название монитора" }, { max: 120, message: "Не больше 120 символов" }]}>
              <Input placeholder="Например: рейтинг BB–AA, YTM 22–25%" maxLength={120} />
            </Form.Item>
            <Row gutter={16}>
              <Col xs={24} md={12}>
                <Form.Item name="minimumRating" label="Рейтинг от" rules={[{ required: true }]}><Select options={ratingOptions} /></Form.Item>
              </Col>
              <Col xs={24} md={12}>
                <Form.Item name="maximumRating" label="Рейтинг до"><Select allowClear placeholder="Без верхней границы" options={ratingOptions} /></Form.Item>
              </Col>
              <Col xs={24} md={12}>
                <Form.Item name="minimumYtm" label="YTM от, %" rules={[{ required: true, type: "number", min: 0 }]}><InputNumber style={{ width: "100%" }} precision={2} /></Form.Item>
              </Col>
              <Col xs={24} md={12}>
                <Form.Item name="maximumYtm" label="YTM до, %" rules={[{ required: true, type: "number", min: 0 }]}><InputNumber style={{ width: "100%" }} precision={2} /></Form.Item>
              </Col>
              <Col xs={24} md={12}>
                <Form.Item name="minimumMaturityDays" label="Срок от, дней"><InputNumber min={0} style={{ width: "100%" }} /></Form.Item>
              </Col>
              <Col xs={24} md={12}>
                <Form.Item name="maximumMaturityDays" label="Срок до, дней"><InputNumber min={0} style={{ width: "100%" }} /></Form.Item>
              </Col>
              <Col xs={24} md={12}>
                <Form.Item name="minimumMedianDailyVolume" label="Медианный объём от, шт." rules={[{ required: true, type: "number", min: 0 }]}><InputNumber style={{ width: "100%" }} /></Form.Item>
              </Col>
              <Col xs={24} md={12}>
                <Form.Item name="offerWindowDays" label="Минимум дней до оферты" tooltip="Бумаги с офертой раньше указанного срока исключаются. Если расчёт до погашения, фильтр не применяется." rules={[{ required: true, type: "number", min: 0 }]}><InputNumber style={{ width: "100%" }} /></Form.Item>
              </Col>
              <Col xs={24} md={12}>
                <Form.Item name="instrumentType" label="Тип купона"><Select options={[{ value: "Any", label: "Любой" }, { value: "Fixed", label: "Фиксированный" }, { value: "Floating", label: "Флоатер" }]} /></Form.Item>
              </Col>
              <Col xs={24} md={12}>
                <Form.Item name="faceUnit" label="Номинал"><Select allowClear showSearch options={faceUnits.map(value => ({ value, label: value }))} /></Form.Item>
              </Col>
              <Col xs={24} md={12}>
                <Form.Item name="currencyId" label="Валюта"><Select allowClear showSearch options={tradingCurrencies.map(value => ({ value, label: value }))} /></Form.Item>
              </Col>
            </Row>
          </Form>
        </Modal>
      </Space>
    </main>
  );
}
